using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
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
    Task<bool> PlayerReadyMix(CCSPlayerController player);
    bool TryLoadSavedMixState();
    void ContinueStartedMatchAfterMapLoad();
    void ClearSavedMixState();
    void SetCurrentMap(string mapName);
    void ResetMix();
    List<string> GetMissingPlayers();
    bool IsPlayerInMatch(string steamId);
    string GetPlayerTeam(string steamId);
    Task ForceStartMatch();
}

/// <summary>
/// Implementação do gerenciador de partidas MIX
/// </summary>
public class MatchManager : IMatchManager
{
    private readonly BasePlugin _plugin;
    private readonly string _apiUrl;
    private readonly string _apiToken;
    private readonly int _minPlayersReady;
    private readonly INoShowReporter? _noShowReporter;
    private MixState? _currentMix;
    private readonly HttpClient _httpClient;
    private readonly SemaphoreSlim _mixLoadLock = new(1, 1);
    private Action<MatchApiResponse>? _onMatchReadyCallback;
    private string? _currentMapName;
    private string MixStatePath => Path.Combine(_plugin.ModuleDirectory, "match_state.json");

    public MatchManager(BasePlugin plugin, string apiUrl, string apiToken, int minPlayersReady = 10, INoShowReporter? noShowReporter = null)
    {
        _plugin = plugin;
        _apiUrl = apiUrl;
        _apiToken = apiToken;
        _minPlayersReady = minPlayersReady;
        _noShowReporter = noShowReporter;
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

    public void SetCurrentMap(string mapName)
    {
        _currentMapName = mapName;
    }

    /// <summary>
    /// Carrega dados da partida atual/ativa da API
    /// </summary>
    public async Task<MatchApiResponse?> LoadCurrentMatchFromApi()
    {
        if (string.IsNullOrWhiteSpace(_apiUrl))
        {
            Console.WriteLine("[Brics] [Mix] Erro: match_api_url não configurada");
            return null;
        }

        try
        {
            Console.WriteLine($"[Brics] [Mix] Buscando partida em: {_apiUrl}");

            var response = await GetMatchApiResponse();
            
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

    private async Task<HttpResponseMessage> GetMatchApiResponse()
    {
        try
        {
            return await _httpClient.GetAsync(_apiUrl);
        }
        catch (HttpRequestException ex) when (IsSslError(ex) && TryBuildHttpFallbackUrl(_apiUrl, out var fallbackUrl))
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

    /// <summary>
    /// Obtém o MIX atual
    /// </summary>
    public MixState? GetCurrentMix()
    {
        return _currentMix;
    }

    /// <summary>
    /// Processa quando um jogador dá !mix
    /// </summary>
    public async Task<bool> PlayerReadyMix(CCSPlayerController player)
    {
        var steamId = player.SteamID.ToString();

        await _mixLoadLock.WaitAsync();
        try
        {
            // Enquanto aguarda jogadores, consulta a API novamente para detectar
            // quando a fila antiga foi substituida por uma nova partida.
            if (_currentMix == null || !_currentMix.IsStarted)
            {
                if (_currentMix == null && player != null && player.IsValid)
                    player.PrintToChat($" {ChatColors.Yellow}[Mix]{ChatColors.Default} Carregando configuração da partida...");

                var matchConfig = await LoadCurrentMatchFromApi();

                if (matchConfig == null && _currentMix == null)
                {
                    Server.NextFrame(() =>
                    {
                        if (player != null && player.IsValid)
                            player.PrintToChat($" {ChatColors.Red}[Mix]{ChatColors.Default} Nenhuma partida ativa no momento!");
                    });
                    Console.WriteLine("[Brics] [Mix] Falha ao carregar configuração da partida");
                    return false;
                }

                if (matchConfig != null && (_currentMix == null || _currentMix.MatchId != matchConfig.MatchId))
                {
                    var previousMatchId = _currentMix?.MatchId;
                    if (_currentMix != null)
                        await ReportMissingPlayersAsync(_currentMix, "new_match_detected");

                    ClearSavedMixState();
                    _currentMix = new MixState
                    {
                        MatchId = matchConfig.MatchId,
                        Configuration = matchConfig,
                        CreatedAt = DateTime.Now,
                        IsStarted = false,
                        HasChangedToMatchMap = false
                    };

                    if (previousMatchId.HasValue)
                        Console.WriteLine($"[Brics] [Mix] Nova partida detectada: #{previousMatchId.Value} -> #{matchConfig.MatchId}");
                    else
                        Console.WriteLine($"[Brics] [Mix] MIX iniciado para partida #{matchConfig.MatchId}");

                    Server.NextFrame(() =>
                    {
                        var prefix = previousMatchId.HasValue ? "Nova partida carregada" : "Partida carregada";
                        Server.PrintToChatAll($" {ChatColors.Gold}[Mix]{ChatColors.Default} {prefix}: {matchConfig.Team1.Name} vs {matchConfig.Team2.Name} (#{matchConfig.MatchId})");
                    });
                }
                else if (matchConfig == null)
                {
                    Console.WriteLine($"[Brics] [Mix] API indisponivel; mantendo partida #{_currentMix!.MatchId}");
                }
            }
        }
        finally
        {
            _mixLoadLock.Release();
        }

        // A continuacao da chamada HTTP pode ocorrer fora da thread principal.
        Server.NextFrame(() => DoPlayerReady(player, steamId));
        return true;
    }

    /// <summary>
    /// Processa o ready de um jogador na thread principal
    /// </summary>
    private void DoPlayerReady(CCSPlayerController player, string steamId)
    {
        if (_currentMix == null || _currentMix.IsStarted)
            return;

        // Verifica se o jogador está na lista da partida
        if (!IsPlayerInMatch(steamId))
        {
            if (player != null && player.IsValid)
                player.PrintToChat($" {ChatColors.Red}[Mix]{ChatColors.Default} Você não está na lista desta partida!");
            return;
        }

        // Verifica se já deu ready
        if (_currentMix.PlayersReady.Contains(steamId))
        {
            if (player != null && player.IsValid)
            {
                player.PrintToChat($" {ChatColors.Yellow}[Mix]{ChatColors.Default} Você já está pronto!");
                ShowMissingPlayers(player);
            }
            return;
        }

        // Adiciona jogador aos prontos
        _currentMix.PlayersReady.Add(steamId);
        var readyCount = _currentMix.PlayersReady.Count;
        var playerName = player?.PlayerName ?? steamId;

        Console.WriteLine($"[Brics] [Mix] {playerName} deu ready ({readyCount}/{_minPlayersReady})");

        var missingPlayers = GetMissingPlayers();

        if (player != null && player.IsValid)
        {
            player.PrintToChat($" {ChatColors.Green}[Mix]{ChatColors.Default} ✓ Você está pronto! ({readyCount}/{_minPlayersReady})");
            if (missingPlayers.Count > 0)
                player.PrintToChat($" {ChatColors.Yellow}[Mix]{ChatColors.Default} Aguardando: {string.Join(", ", missingPlayers)}");
        }

        Server.PrintToChatAll($" {ChatColors.Green}[Mix]{ChatColors.Default} {playerName} está pronto! ({readyCount}/{_minPlayersReady})");
        if (missingPlayers.Count > 0)
            Server.PrintToChatAll($" {ChatColors.Yellow}[Mix]{ChatColors.Default} Aguardando: {string.Join(", ", missingPlayers)}");

        // Se atingiu o mínimo, inicia a partida
        if (readyCount >= _minPlayersReady)
        {
            Console.WriteLine($"[Brics] [Mix] Mínimo atingido! Iniciando partida... (ready={readyCount}, min={_minPlayersReady})");
            _ = StartMatch();
        }
        else
        {
            Console.WriteLine($"[Brics] [Mix] Aguardando mais jogadores (ready={readyCount}, min={_minPlayersReady})");
        }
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

        // Bloqueia chamadas repetidas de !start enquanto o envio esta em andamento.
        _currentMix.IsStarted = true;
        Console.WriteLine($"[Brics] [Mix] ⚠ INÍCIO FORÇADO por administrador (ready={_currentMix.PlayersReady.Count}, min={_minPlayersReady})");

        await ReportMissingPlayersAsync(_currentMix, "forced_start");
        
        Server.NextFrame(() =>
        {
            _ = StartMatch();
        });

        await Task.CompletedTask;
    }

    private async Task ReportMissingPlayersAsync(MixState mix, string reason)
    {
        if (_noShowReporter == null || mix.Configuration == null)
            return;

        var players = mix.Configuration.Team1.Players
            .Concat(mix.Configuration.Team2.Players)
            .Where(player => !mix.PlayersReady.Contains(player.Key))
            .GroupBy(player => player.Key, StringComparer.Ordinal)
            .Select(group => new NoShowPlayerPayload
            {
                SteamId = group.Key,
                Name = group.First().Value
            })
            .ToList();

        if (players.Count == 0)
            return;

        Console.WriteLine($"[Brics] [NoShow] Identificados {players.Count} faltoso(s) na partida #{mix.MatchId}. Motivo={reason}");
        await _noShowReporter.ReportAsync(new NoShowMatchPayload
        {
            MatchId = mix.MatchId,
            Reason = reason,
            DetectedAt = DateTime.UtcNow,
            Players = players
        });
    }

    /// <summary>
    /// Inicia o round de faca quando todos estao prontos.
    /// </summary>
    private async Task StartMatch()
    {
        if (_currentMix == null || _currentMix.Configuration == null)
            return;

        _currentMix.IsStarted = true;

        Console.WriteLine($"[Brics] [Mix] Todos prontos na partida #{_currentMix.MatchId}. Iniciando round de faca...");

        try
        {
            var config = _currentMix.Configuration;

            KickPlayersOutsideMatch(config);
            KickAllBotsBeforeMapChange();

            Server.PrintToChatAll($" {ChatColors.Gold}[Mix]{ChatColors.Default} Todos prontos! Iniciando round de faca...");

            Server.PrintToChatAll($" {ChatColors.Gold}[Mix]{ChatColors.Default} Partida: {config.Team1.Name} vs {config.Team2.Name}");

            MoveToCompetitiveMatchMap(config);

            Console.WriteLine("[Brics] [Mix] Round de faca solicitado com sucesso");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Brics] [Mix] Erro ao iniciar round de faca: {ex.Message}");
        }

        await Task.CompletedTask;
    }

    private void KickPlayersOutsideMatch(MatchApiResponse config)
    {
        var allowedSteamIds = new HashSet<string>(config.Team1.Players.Keys, StringComparer.Ordinal);
        foreach (var steamId in config.Team2.Players.Keys)
            allowedSteamIds.Add(steamId);

        foreach (var player in Utilities.GetPlayers())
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

    private void KickAllBotsBeforeMapChange()
    {
        Server.ExecuteCommand("bot_quota_mode normal");
        Server.ExecuteCommand("bot_join_after_player 0");
        Server.ExecuteCommand("bot_quota 0");
        Server.ExecuteCommand("bot_kick");
        Server.ExecuteCommand("bot_kick all");

        var bots = Utilities.GetPlayers()
            .Where(player => player != null && player.IsValid && player.IsBot)
            .ToList();

        foreach (var bot in bots)
        {
            try
            {
                Server.ExecuteCommand($"kickid {bot.UserId}");
                Console.WriteLine($"[Brics] [Mix] Bot removido antes da troca de mapa: {bot.PlayerName}");
            }
            catch { }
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

            _currentMix = state;
            Console.WriteLine($"[Brics] [Mix] Estado do MIX restaurado: partida #{state.MatchId}");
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
        if (_currentMix != null)
        {
            Console.WriteLine($"[Brics] [Mix] MIX resetado (partida #{_currentMix.MatchId})");
            _currentMix = null;
        }

        ClearSavedMixState();
    }

    /// <summary>
    /// Retorna lista de jogadores que ainda não deram ready
    /// Baseado no min_players_ready configurado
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

        // Pega jogadores que ainda não deram ready (até o limite necessário)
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
