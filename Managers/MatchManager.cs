using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using CounterStrikeSharp.API.Modules.Timers;
using System.Text.Json;
using Brics.Models;

namespace Brics.Managers;

/// <summary>
/// Gerenciador de partidas MIX do jogo
/// Interface para desacoplar de dependências
/// </summary>
public interface IMatchManager
{
    Task<MatchApiResponse?> LoadCurrentMatchFromApi();
    MixState? GetCurrentMix();
    void StartMatchSearch();
    void StopMatchSearch();
    bool SelectServer(long serverId);
    long SelectedServerId { get; }
    Task RefreshConnectedPlayers();
    bool TryLoadSavedMixState();
    void ContinueStartedMatchAfterMapLoad();
    void ClearSavedMixState();
    void SetCurrentMap(string mapName);
    void ResetMix();
    List<string> GetMissingPlayers();
    bool IsPlayerInMatch(string steamId);
    string GetPlayerTeam(string steamId);
    Task ForceStartMatch();
    bool TryStartAutomaticTest(string testerSteamId);
}

/// <summary>
/// Implementação do gerenciador de partidas MIX
/// </summary>
public class MatchManager : IMatchManager
{
    private const int AutomaticStartStableSeconds = 3;
    private readonly BasePlugin _plugin;
    private readonly string _backendBaseUrl;
    private string _apiUrl;
    private readonly string _apiToken;
    private readonly int _minPlayersReady;
    private long _serverId;
    private MixState? _currentMix;
    private readonly HttpClient _httpClient;
    private readonly SemaphoreSlim _matchLoadGate = new(1, 1);
    private Action<MatchApiResponse>? _onMatchReadyCallback;
    private Action<long, long>? _onMatchReplacementCallback;
    private Action<MixState>? _onMatchLoadedCallback;
    private string? _currentMapName;
    private bool _automaticStartScheduled;
    private bool _replacementScheduled;
    private int _stateGeneration;
    private CounterStrikeSharp.API.Modules.Timers.Timer? _matchSearchTimer;
    private string MixStatePath => Path.Combine(_plugin.ModuleDirectory, "match_state.json");

    public long SelectedServerId => _serverId;

    public MatchManager(BasePlugin plugin, string backendBaseUrl, string apiToken, int minPlayersReady = 10, long serverId = 0)
    {
        _plugin = plugin;
        _backendBaseUrl = backendBaseUrl.TrimEnd('/');
        _apiUrl = BuildMatchApiUrl(serverId);
        _apiToken = apiToken;
        _minPlayersReady = minPlayersReady;
        _serverId = serverId;
        _httpClient = new HttpClient();
        
        // Adiciona headers padrão
        _httpClient.DefaultRequestHeaders.Add("User-Agent", "BricsPlugin/2.4.0");
        _httpClient.DefaultRequestHeaders.Add("Accept", "application/json");
        
        if (!string.IsNullOrWhiteSpace(_apiToken))
        {
            _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {_apiToken}");
        }
    }

    public void SetOnMatchReadyCallback(Action<MatchApiResponse> callback)
    {
        _onMatchReadyCallback = callback;
    }

    public void SetOnMatchReplacementCallback(Action<long, long> callback)
    {
        _onMatchReplacementCallback = callback;
    }

    public void SetOnMatchLoadedCallback(Action<MixState> callback)
    {
        _onMatchLoadedCallback = callback;
    }

    public void SetCurrentMap(string mapName)
    {
        _currentMapName = mapName;
    }

    public bool SelectServer(long serverId)
    {
        if (!RoomClosePayload.IsValidId(serverId) || _currentMix?.IsStarted == true)
            return false;

        if (_serverId == serverId)
        {
            StartMatchSearch();
            return true;
        }

        ResetMix();
        _serverId = serverId;
        _apiUrl = BuildMatchApiUrl(serverId);
        Console.WriteLine($"[Brics] [Server] Endpoint MIX alterado para {_apiUrl}");
        StartMatchSearch();
        return true;
    }

    private string BuildMatchApiUrl(long serverId) => RoomClosePayload.IsValidId(serverId)
        ? $"{_backendBaseUrl}/sala/partida-id-{serverId}"
        : string.Empty;

    /// <summary>
    /// Carrega dados da partida atual/ativa da API
    /// </summary>
    public async Task<MatchApiResponse?> LoadCurrentMatchFromApi()
    {
        var apiUrl = _apiUrl;
        if (!RoomClosePayload.IsValidId(_serverId) || string.IsNullOrWhiteSpace(apiUrl))
        {
            Console.WriteLine("[Brics] [Mix] Nenhum servidor selecionado. Use !addserver <numero>.");
            return null;
        }

        try
        {
            Console.WriteLine($"[Brics] [Mix] Buscando partida em: {apiUrl}");

            var response = await GetMatchApiResponse(apiUrl);
            
            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync();
                Console.WriteLine($"[Brics] [Mix] Erro HTTP {response.StatusCode} ao buscar partida");
                Console.WriteLine($"[Brics] [Mix] Resposta da API: {errorBody}");
                return null;
            }

            var json = await response.Content.ReadAsStringAsync();
            var matchData = JsonSerializer.Deserialize<MatchApiResponse>(json);

            if (matchData == null)
            {
                Console.WriteLine("[Brics] [Mix] Erro ao desserializar dados da partida");
                return null;
            }

            if (!RoomClosePayload.IsValidId(matchData.MatchId) || !RoomClosePayload.IsValidId(_serverId))
            {
                Console.WriteLine("[Brics] [Mix] matchid ou servidor_id invalido; esperado inteiro positivo seguro.");
                return null;
            }
            if (!RoomClosePayload.IsSingleMap(matchData))
            {
                Console.WriteLine("[Brics] [Mix] Configuracao recusada: este plugin suporta apenas partidas de um mapa (num_maps=1, maplist com um mapa).");
                return null;
            }

            Console.WriteLine($"[Brics] [Mix] Partida carregada: {matchData.Team1.Name} vs {matchData.Team2.Name} (ID: {matchData.MatchId})");
            return matchData;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Brics] [Mix] Erro ao carregar partida: {ex.Message}");
            if (ex.InnerException != null)
                Console.WriteLine($"[Brics] [Mix] Detalhe: {ex.InnerException.Message}");
            if (ex.InnerException?.InnerException != null)
                Console.WriteLine($"[Brics] [Mix] Detalhe interno: {ex.InnerException.InnerException.Message}");
            return null;
        }
    }

    private async Task<HttpResponseMessage> GetMatchApiResponse(string apiUrl)
    {
        try
        {
            return await _httpClient.GetAsync(apiUrl);
        }
        catch (HttpRequestException ex) when (IsSslError(ex) && TryBuildHttpFallbackUrl(apiUrl, out var fallbackUrl))
        {
            Console.WriteLine($"[Brics] [Mix] Falha SSL em HTTPS: {ex.Message}");
            if (ex.InnerException != null)
                Console.WriteLine($"[Brics] [Mix] SSL detalhe: {ex.InnerException.Message}");

            Console.WriteLine($"[Brics] [Mix] Tentando fallback HTTP: {fallbackUrl}");
            return await _httpClient.GetAsync(fallbackUrl);
        }
    }

    private static bool TryBuildHttpFallbackUrl(string url, out string fallbackUrl)
    {
        fallbackUrl = string.Empty;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            return false;

        var builder = new UriBuilder(uri)
        {
            Scheme = Uri.UriSchemeHttp,
            Port = -1
        };

        fallbackUrl = builder.Uri.ToString();
        return true;
    }

    private static bool IsSslError(Exception ex)
    {
        for (Exception? current = ex; current != null; current = current.InnerException)
        {
            var typeName = current.GetType().FullName ?? string.Empty;
            if (typeName.Contains("AuthenticationException", StringComparison.OrdinalIgnoreCase))
                return true;
            if (current.Message.Contains("SSL", StringComparison.OrdinalIgnoreCase))
                return true;
            if (current.Message.Contains("TLS", StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static string GetApiEndpointPreview(string apiUrl)
    {
        if (Uri.TryCreate(apiUrl, UriKind.Absolute, out var uri))
        {
            var endpoint = uri.Segments.LastOrDefault()?.Trim('/');
            if (!string.IsNullOrWhiteSpace(endpoint))
                return $".../{endpoint}";
        }

        return "...";
    }

    /// <summary>
    /// Obtém o MIX atual
    /// </summary>
    public MixState? GetCurrentMix()
    {
        return _currentMix;
    }

    /// <summary>
    /// Procura imediatamente e repete a cada 10 segundos durante a espera dos
    /// jogadores. Alem de encontrar salas, detecta a troca do matchid na API.
    /// </summary>
    public void StartMatchSearch()
    {
        if (!RoomClosePayload.IsValidId(_serverId))
        {
            StopMatchSearch();
            Console.WriteLine("[Brics] [Mix] Monitoramento aguardando selecao via !addserver <numero>");
            return;
        }

        if (_currentMix?.IsStarted == true)
        {
            StopMatchSearch();
            return;
        }

        if (_matchSearchTimer != null)
        {
            Server.NextFrame(SynchronizeConnectedPlayers);
            return;
        }

        Console.WriteLine("[Brics] [Mix] Monitoramento automatico iniciado (intervalo: 10 segundos)");
        _ = CheckForMatchUpdate();
        _matchSearchTimer = _plugin.AddTimer(10.0f, PollForMatch, TimerFlags.REPEAT);
        Server.NextFrame(SynchronizeConnectedPlayers);
    }

    public void StopMatchSearch()
    {
        if (_matchSearchTimer == null)
            return;

        _matchSearchTimer.Kill();
        _matchSearchTimer = null;
        Console.WriteLine("[Brics] [Mix] Monitoramento automatico encerrado");
    }

    private void PollForMatch()
    {
        if (_currentMix?.IsStarted == true)
        {
            StopMatchSearch();
            return;
        }

        Console.WriteLine("[Brics] [Mix] Procurando partida disponivel...");
        _ = CheckForMatchUpdate();
    }

    /// <summary>
    /// Carrega a partida e sincroniza os jogadores que terminaram de conectar.
    /// </summary>
    public async Task RefreshConnectedPlayers()
    {
        if (!RoomClosePayload.IsValidId(_serverId) || _currentMix?.IsStarted == true)
            return;

        if (_currentMix == null)
            await CheckForMatchUpdate();

        Server.NextFrame(SynchronizeConnectedPlayers);
    }

    private async Task CheckForMatchUpdate()
    {
        if (_currentMix?.IsStarted == true || _replacementScheduled)
            return;

        var generation = Volatile.Read(ref _stateGeneration);
        // Eventos de mapa, conexoes e o polling podem ocorrer juntos. Se ja
        // existe um GET em andamento, nao enfileire outra requisicao.
        if (!await _matchLoadGate.WaitAsync(0))
            return;
        try
        {
            var matchConfig = await LoadCurrentMatchFromApi();
            if (matchConfig == null)
            {
                Console.WriteLine($"[Brics] [Mix] Nenhuma partida encontrada em {GetApiEndpointPreview(_apiUrl)}");
                if (_currentMix == null)
                {
                    Server.NextFrame(() =>
                        Server.PrintToChatAll($" {ChatColors.Yellow}[Mix]{ChatColors.Default} Nenhuma partida iniciada. Crie uma sala no servidor {ChatColors.Green}#{_serverId}{ChatColors.Default}."));
                }
                return;
            }

            if (generation != Volatile.Read(ref _stateGeneration))
                return;

            if (_currentMix == null)
            {
                _currentMix = new MixState
                {
                    MatchId = matchConfig.MatchId,
                    ServerId = _serverId,
                    Configuration = matchConfig,
                    CreatedAt = DateTime.Now,
                    IsStarted = false,
                    HasChangedToMatchMap = false
                };

                Console.WriteLine($"[Brics] [Mix] Partida #{matchConfig.MatchId} carregada; aguardando jogadores conectados");
                var loadedMix = _currentMix;
                _onMatchLoadedCallback?.Invoke(loadedMix);
                Server.NextFrame(() =>
                {
                    Server.PrintToChatAll($" {ChatColors.Gold}[Mix]{ChatColors.Default} Partida carregada: {matchConfig.Team1.Name} vs {matchConfig.Team2.Name}");
                    SynchronizeConnectedPlayers();
                });
                return;
            }

            if (_currentMix.MatchId == matchConfig.MatchId)
                return;

            var previousMatchId = _currentMix.MatchId;
            _replacementScheduled = true;
            Console.WriteLine($"[Brics] [Mix] Nova partida detectada: #{previousMatchId} -> #{matchConfig.MatchId}");
            Server.NextFrame(() =>
            {
                StopMatchSearch();
                Server.PrintToChatAll(
                    $" {ChatColors.Gold}[Mix]{ChatColors.Default} Nova partida {ChatColors.Green}#{matchConfig.MatchId}{ChatColors.Default} detectada. Cancelando a partida #{previousMatchId} e preparando o servidor...");
                _onMatchReplacementCallback?.Invoke(previousMatchId, matchConfig.MatchId);
            });
        }
        finally
        {
            _matchLoadGate.Release();
        }

    }

    private void SynchronizeConnectedPlayers()
    {
        if (_currentMix?.Configuration == null || _currentMix.IsStarted)
            return;

        var previousCount = _currentMix.PlayersReady.Count;
        _currentMix.PlayersReady = GetConnectedMatchPlayerIds(_currentMix.Configuration);
        var connectedCount = _currentMix.PlayersReady.Count;

        if (connectedCount != previousCount)
        {
            Console.WriteLine($"[Brics] [Mix] Jogadores da partida conectados: {connectedCount}/{_minPlayersReady}");
            Server.PrintToChatAll($" {ChatColors.Green}[Mix]{ChatColors.Default} Jogadores conectados: {connectedCount}/{_minPlayersReady}");
        }

        if (connectedCount >= _minPlayersReady)
            ScheduleAutomaticStart();
    }

    private static HashSet<string> GetConnectedMatchPlayerIds(MatchApiResponse config)
    {
        var allowed = new HashSet<string>(config.Team1.Players.Keys, StringComparer.Ordinal);
        allowed.UnionWith(config.Team2.Players.Keys);

        return Utilities.GetPlayers().ToList()
            .Where(player => player != null && player.IsValid && !player.IsBot)
            .Where(player => player.Connected == PlayerConnectedState.Connected)
            .Select(player => player.SteamID.ToString())
            .Where(allowed.Contains)
            .ToHashSet(StringComparer.Ordinal);
    }

    private void ScheduleAutomaticStart()
    {
        ScheduleAutomaticStart(
            _minPlayersReady, forceStart: false, testMode: false, temporaryAllowedSteamId: null);
    }

    private void ScheduleAutomaticStart(
        int requiredPlayers,
        bool forceStart,
        bool testMode,
        string? temporaryAllowedSteamId)
    {
        if (_automaticStartScheduled || _currentMix?.IsStarted != false)
            return;

        _automaticStartScheduled = true;
        var scheduledMix = _currentMix;
        var generation = Volatile.Read(ref _stateGeneration);

        Console.WriteLine(testMode
            ? $"[Brics] [Mix] Teste solo do inicio automatico; aguardando {AutomaticStartStableSeconds}s de estabilidade"
            : $"[Brics] [Mix] Minimo conectado atingido; aguardando {AutomaticStartStableSeconds}s de estabilidade");
        WaitForStableAutomaticStart(
            scheduledMix, generation, stableSeconds: 0, requiredPlayers, forceStart, testMode,
            temporaryAllowedSteamId);
    }

    private void WaitForStableAutomaticStart(
        MixState scheduledMix,
        int generation,
        int stableSeconds,
        int requiredPlayers,
        bool forceStart,
        bool testMode,
        string? temporaryAllowedSteamId)
    {
        if (generation != Volatile.Read(ref _stateGeneration) ||
            !ReferenceEquals(_currentMix, scheduledMix))
        {
            // Um callback antigo nao pode limpar o agendamento de uma partida nova.
            return;
        }

        if (scheduledMix.Configuration == null || scheduledMix.IsStarted)
        {
            _automaticStartScheduled = false;
            return;
        }

        scheduledMix.PlayersReady = GetConnectedMatchPlayerIds(scheduledMix.Configuration);
        var connectedCount = scheduledMix.PlayersReady.Count;
        if (connectedCount < requiredPlayers)
        {
            _automaticStartScheduled = false;
            Console.WriteLine($"[Brics] [Mix] Inicio automatico cancelado durante a estabilidade: {connectedCount}/{requiredPlayers} conectados");
            return;
        }

        if (stableSeconds >= AutomaticStartStableSeconds)
        {
            Console.WriteLine(testMode
                ? $"[Brics] [Mix] Teste solo estavel por {AutomaticStartStableSeconds}s; executando inicio automatico forcado"
                : $"[Brics] [Mix] Conexoes estaveis por {AutomaticStartStableSeconds}s; iniciando partida automaticamente");
            StartMatch(force: forceStart, temporaryAllowedSteamId);
            return;
        }

        _plugin.AddTimer(1.0f, () =>
            WaitForStableAutomaticStart(
                scheduledMix, generation, stableSeconds + 1, requiredPlayers, forceStart, testMode,
                temporaryAllowedSteamId));
    }

    public bool TryStartAutomaticTest(string testerSteamId)
    {
        if (string.IsNullOrWhiteSpace(testerSteamId) || _currentMix?.Configuration == null ||
            _currentMix.IsStarted || _automaticStartScheduled)
            return false;

        // O modo de teste percorre o mesmo contador e as mesmas leituras da lista
        // de jogadores, mas ignora o minimo de 10 e preserva o executor mesmo
        // quando a conta administrativa nao pertence aos times da sala.
        ScheduleAutomaticStart(
            requiredPlayers: 0, forceStart: true, testMode: true,
            temporaryAllowedSteamId: testerSteamId);
        return true;
    }

    /// <summary>
    /// Força o início da partida (comando admin)
    /// </summary>
    public async Task ForceStartMatch()
    {
        if (_currentMix == null || _currentMix.Configuration == null)
        {
            Console.WriteLine("[Brics] [Mix] Não há partida configurada para iniciar!");
            return;
        }

        if (_currentMix.IsStarted)
        {
            Console.WriteLine("[Brics] [Mix] Partida já foi iniciada!");
            return;
        }

        Console.WriteLine($"[Brics] [Mix] ⚠ INÍCIO FORÇADO por administrador (conectados={_currentMix.PlayersReady.Count}, min={_minPlayersReady})");
        
        Server.NextFrame(() => StartMatch(force: true));

        await Task.CompletedTask;
    }

    /// <summary>
    /// Muda para o mapa competitivo quando todos estao conectados.
    /// </summary>
    private void StartMatch(bool force, string? temporaryAllowedSteamId = null)
    {
        _automaticStartScheduled = false;

        if (_currentMix == null || _currentMix.Configuration == null)
            return;

        // O ultimo jogador pode sair entre o evento de conexao e este frame.
        if (!force)
        {
            _currentMix.PlayersReady = GetConnectedMatchPlayerIds(_currentMix.Configuration);
            if (_currentMix.PlayersReady.Count < _minPlayersReady)
            {
                Console.WriteLine($"[Brics] [Mix] Inicio cancelado: somente {_currentMix.PlayersReady.Count}/{_minPlayersReady} jogadores continuam conectados");
                return;
            }
        }

        if (_currentMix.IsStarted)
            return;

        StopMatchSearch();
        _currentMix.IsStarted = true;

        Console.WriteLine($"[Brics] [Mix] Todos conectados na partida #{_currentMix.MatchId}. Mudando para o mapa competitivo...");

        try
        {
            var config = _currentMix.Configuration;

            GameplayBotManager.RemoveAllGameplayBots("inicio da partida");
            KickPlayersOutsideMatch(config, temporaryAllowedSteamId);

            Server.PrintToChatAll($" {ChatColors.Gold}[Mix]{ChatColors.Default} Todos conectados! Preparando a partida...");

            Server.PrintToChatAll($" {ChatColors.Gold}[Mix]{ChatColors.Default} Partida: {config.Team1.Name} vs {config.Team2.Name}");

            MoveToCompetitiveMatchMap(config);

            Console.WriteLine("[Brics] [Mix] Round de faca solicitado com sucesso");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Brics] [Mix] Erro ao iniciar round de faca: {ex.Message}");
        }

    }

    private void KickPlayersOutsideMatch(MatchApiResponse config, string? temporaryAllowedSteamId)
    {
        var allowedSteamIds = new HashSet<string>(config.Team1.Players.Keys, StringComparer.Ordinal);
        foreach (var steamId in config.Team2.Players.Keys)
            allowedSteamIds.Add(steamId);
        if (!string.IsNullOrWhiteSpace(temporaryAllowedSteamId))
            allowedSteamIds.Add(temporaryAllowedSteamId);

        // kickid altera a colecao nativa; use um snapshot estavel.
        foreach (var player in Utilities.GetPlayers().ToList())
        {
            if (player == null || !player.IsValid || player.IsBot)
                continue;

            var steamId = player.SteamID.ToString();
            if (allowedSteamIds.Contains(steamId))
                continue;

            var playerName = player.PlayerName;
            player.PrintToChat($" {ChatColors.Red}[Mix]{ChatColors.Default} Voce nao esta nos times desta partida.");
            Server.ExecuteCommand($"kickid {player.UserId}");
            Console.WriteLine($"[Brics] [Mix] Jogador fora dos times removido antes da faca: {playerName} ({steamId})");
        }
    }

    private void SaveCurrentMixState()
    {
        if (_currentMix == null)
            return;

        try
        {
            var json = JsonSerializer.Serialize(_currentMix);
            File.WriteAllText(MixStatePath, json);
            Console.WriteLine($"[Brics] [Mix] Estado do MIX salvo: {MixStatePath}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Brics] [Mix] Erro ao salvar estado do MIX: {ex.Message}");
        }
    }

    public bool TryLoadSavedMixState()
    {
        if (!File.Exists(MixStatePath))
            return false;

        try
        {
            var json = File.ReadAllText(MixStatePath);
            var state = JsonSerializer.Deserialize<MixState>(json);
            if (state == null || state.Configuration == null)
                return false;

            if (!RoomClosePayload.IsValidId(_serverId) || !RoomClosePayload.IsValidId(state.MatchId) ||
                !RoomClosePayload.IsValidId(state.ServerId) || state.ServerId != _serverId ||
                state.MatchId != state.Configuration.MatchId || !RoomClosePayload.IsSingleMap(state.Configuration))
            {
                Console.WriteLine("[Brics] [Mix] Estado salvo pertence a outro servidor ou tem identidade invalida; nao restaurado.");
                ClearSavedMixState();
                return false;
            }

            _currentMix = state;
            Console.WriteLine($"[Brics] [Mix] Estado do MIX restaurado: partida #{state.MatchId}");
            _onMatchLoadedCallback?.Invoke(state);
            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Brics] [Mix] Erro ao restaurar estado do MIX: {ex.Message}");
            return false;
        }
    }

    public void ContinueStartedMatchAfterMapLoad()
    {
        if (_currentMix?.Configuration == null || !_currentMix.IsStarted)
            return;

        StopMatchSearch();
        var config = _currentMix.Configuration;
        ClearSavedMixState();

        Console.WriteLine("[Brics] [Mix] Mapa competitivo carregado. Iniciando preparacao da faca...");
        _plugin.AddTimer(2.0f, () => _onMatchReadyCallback?.Invoke(config));
    }

    public void ClearSavedMixState()
    {
        try
        {
            if (File.Exists(MixStatePath))
                File.Delete(MixStatePath);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Brics] [Mix] Erro ao limpar estado salvo do MIX: {ex.Message}");
        }
    }

    private void MoveToCompetitiveMatchMap(MatchApiResponse config)
    {
        if (_currentMix == null)
            return;

        GameplayBotManager.EnsureCompetitiveServerConfig();
        _currentMix.HasChangedToMatchMap = true;
        SaveCurrentMixState();

        var firstMap = config.MapList.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(firstMap))
        {
            Console.WriteLine("[Brics] [Mix] Partida sem mapa configurado; recarregando mapa atual em competitivo");
            firstMap = _currentMapName ?? "de_mirage";
        }

        Server.ExecuteCommand("game_type 0");
        Server.ExecuteCommand("game_mode 1");

        Server.PrintToChatAll($" {ChatColors.Gold}[Mix]{ChatColors.Default} Mudando para competitivo em {ChatColors.Green}{firstMap}{ChatColors.Default}...");
        _plugin.AddTimer(1.0f, () =>
        {
            Server.ExecuteCommand($"changelevel {firstMap}");
            Console.WriteLine($"[Brics] [Mix] Mudando para competitivo no mapa da partida: {firstMap}");
        });
    }

    /// <summary>
    /// Reseta o estado do MIX
    /// </summary>
    public void ResetMix()
    {
        Interlocked.Increment(ref _stateGeneration);
        _automaticStartScheduled = false;
        _replacementScheduled = false;
        StopMatchSearch();
        if (_currentMix != null)
        {
            Console.WriteLine($"[Brics] [Mix] MIX resetado (partida #{_currentMix.MatchId})");
            _currentMix = null;
        }

        ClearSavedMixState();
    }

    /// <summary>
    /// Retorna os jogadores da partida que ainda nao estao conectados.
    /// A quantidade respeita min_players_ready.
    /// </summary>
    public List<string> GetMissingPlayers()
    {
        if (_currentMix == null || _currentMix.Configuration == null)
            return new List<string>();

        var readyCount = _currentMix.PlayersReady.Count;
        
        // Se já atingiu o mínimo necessário, não há jogadores faltando
        if (readyCount >= _minPlayersReady)
            return new List<string>();

        var missing = new List<string>();
        var config = _currentMix.Configuration;
        var playersNeeded = _minPlayersReady - readyCount;

        // Pega jogadores que ainda nao estao conectados (ate o limite necessario)
        // Verifica time 1
        foreach (var player in config.Team1.Players)
        {
            if (!_currentMix.PlayersReady.Contains(player.Key))
            {
                missing.Add(player.Value);
                if (missing.Count >= playersNeeded)
                    return missing;
            }
        }

        // Verifica time 2
        foreach (var player in config.Team2.Players)
        {
            if (!_currentMix.PlayersReady.Contains(player.Key))
            {
                missing.Add(player.Value);
                if (missing.Count >= playersNeeded)
                    return missing;
            }
        }

        return missing;
    }

    /// <summary>
    /// Mostra jogadores que faltam para um jogador específico
    /// </summary>
    private void ShowMissingPlayers(CCSPlayerController player)
    {
        var missing = GetMissingPlayers();
        if (missing.Count == 0)
            return;

        player.PrintToChat($" {ChatColors.Yellow}[Mix]{ChatColors.Default} Aguardando: {string.Join(", ", missing)}");
    }

    /// <summary>
    /// Mostra jogadores que faltam para todos no servidor
    /// </summary>
    private void ShowMissingPlayersToAll()
    {
        var missing = GetMissingPlayers();
        if (missing.Count == 0)
            return;

        Server.PrintToChatAll($" {ChatColors.Yellow}[Mix]{ChatColors.Default} Aguardando: {string.Join(", ", missing)}");
    }

    /// <summary>
    /// Verifica se um jogador está na partida configurada
    /// </summary>
    public bool IsPlayerInMatch(string steamId)
    {
        if (_currentMix == null || _currentMix.Configuration == null)
            return false;

        return _currentMix.Configuration.Team1.Players.ContainsKey(steamId) ||
               _currentMix.Configuration.Team2.Players.ContainsKey(steamId);
    }

    /// <summary>
    /// Retorna o time do jogador (team1, team2 ou spectator)
    /// </summary>
    public string GetPlayerTeam(string steamId)
    {
        if (_currentMix == null || _currentMix.Configuration == null)
            return "spectator";

        if (_currentMix.Configuration.Team1.Players.ContainsKey(steamId))
            return "team1";
        
        if (_currentMix.Configuration.Team2.Players.ContainsKey(steamId))
            return "team2";

        return "spectator";
    }
}
