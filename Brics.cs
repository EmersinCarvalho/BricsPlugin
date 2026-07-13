using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Commands;
using CounterStrikeSharp.API.Modules.Utils;
using System.Text.Json.Serialization;
using Brics.Cvars;
using Brics.Managers;
using Brics.Commands;
using Brics.Models;

namespace Brics;

/// <summary>
/// Configuração do plugin Brics
/// </summary>
public class BricsConfig : BasePluginConfig
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = false;

    [JsonPropertyName("mensagem_boas_vindas")]
    public string MensagemBoasVindas { get; set; } = "Welcome to server, {NOME}!";

    [JsonPropertyName("mostrar_no_chat")]
    public bool MostrarNoChat { get; set; } = true;

    [JsonPropertyName("mostrar_no_centro")]
    public bool MostrarNoCentro { get; set; } = true;

    [JsonPropertyName("cor_mensagem")]
    public string CorMensagem { get; set; } = "Green";

    [JsonPropertyName("api_url")]
    public string ApiUrl { get; set; } = "";

    [JsonPropertyName("api_token")]
    public string ApiToken { get; set; } = "";

    [JsonPropertyName("match_api_url")]
    public string MatchApiUrl { get; set; } = "";

    [JsonPropertyName("match_api_token")]
    public string MatchApiToken { get; set; } = "";

    [JsonPropertyName("min_players_ready")]
    public int MinPlayersReady { get; set; } = 10;

    [JsonPropertyName("rank_enabled")]
    public bool RankEnabled { get; set; } = false;

    [JsonPropertyName("rank_api_url")]
    public string RankApiUrl { get; set; } = "";

    [JsonPropertyName("rank_api_token")]
    public string RankApiToken { get; set; } = "";

    [JsonPropertyName("no_show_enabled")]
    public bool NoShowEnabled { get; set; } = true;

    [JsonPropertyName("no_show_api_url")]
    public string NoShowApiUrl { get; set; } = "";

    [JsonPropertyName("demo_enabled")]
    public bool DemoEnabled { get; set; } = true;

    [JsonPropertyName("demo_prefix")]
    public string DemoPrefix { get; set; } = "brics";

    [JsonPropertyName("demo_api_url")]
    public string DemoApiUrl { get; set; } = "";

    [JsonPropertyName("demo_api_token")]
    public string DemoApiToken { get; set; } = "";

    [JsonPropertyName("demo_auto_record")]
    public bool DemoAutoRecord { get; set; } = true;

    [JsonPropertyName("demo_server_storage_enabled")]
    public bool DemoServerStorageEnabled { get; set; } = true;

    [JsonPropertyName("demo_server_storage_folder")]
    public string DemoServerStorageFolder { get; set; } = "demos";

    [JsonPropertyName("demo_server_storage_max_files")]
    public int DemoServerStorageMaxFiles { get; set; } = 7;
}

/// <summary>
/// Plugin principal Brics - Coordena todos os módulos
/// </summary>
public class Brics : BasePlugin
{
    public override string ModuleName => "Brics";
    public override string ModuleVersion => "2.4.0";
    public override string ModuleAuthor => "Lapiz da Silva";
    public override string ModuleDescription => "Plugin Brics - Sistema modular de boas-vindas, cargos, comandos e MIX";

    // Configuração
    public BricsConfig Config { get; set; } = new BricsConfig();

    // Managers
    private ICargoManager? _cargoManager;
    private IWelcomeManager? _welcomeManager;
    private IChatManager? _chatManager;
    private ISkinManager? _skinManager;
    private IMatchManager? _matchManager;
    private IWarmupManager? _warmupManager;
    private IBeforeKnifeRoundManager? _beforeKnifeRoundManager;
    private IKnifeRoundManager? _knifeRoundManager;
    private IMatchRoundLiveManager? _matchRoundLiveManager;
    private IPlayerDisciplineManager? _playerDisciplineManager;
    private IRankStatsManager? _rankStatsManager;
    private IDemoManager? _demoManager;
    private IDemoStorageManager? _demoStorageManager;
    private MatchMapFlowManager? _matchMapFlowManager;
    private PlayerConnectionManager? _playerConnectionManager;
    private GameEventManager? _gameEventManager;
    private string? _currentMapName;

    // Commands
    private SystemCommands? _systemCommands;
    private ChatCommandRouter? _chatCommandRouter;

    public override void Load(bool hotReload)
    {
        Console.WriteLine("[Brics] ========================================");
        Console.WriteLine("[Brics] Iniciando plugin Brics v2.4.0 (Sistema MIX)");
        Console.WriteLine("[Brics] ========================================");

        LoadEmbeddedConfig();

        // Inicializa os Managers
        InitializeManagers();
        _matchMapFlowManager = new MatchMapFlowManager(this, _matchManager, _warmupManager);
        _playerConnectionManager = new PlayerConnectionManager(this, _welcomeManager, _cargoManager, _warmupManager);
        _gameEventManager = new GameEventManager(this, _matchManager, _knifeRoundManager, _matchRoundLiveManager, _warmupManager, _rankStatsManager);

        // Inicializa os Commands
        InitializeCommands();

        // Registra os listeners
        RegisterListeners();

        // Informacoes sobre configuracao
        Console.WriteLine("[Brics] Configuracao embutida no plugin via Cvars/BricsCvars.cs");
        Console.WriteLine("[Brics] Para alterar URLs/tokens, edite BricsCvars.cs e recompile a DLL");

        // Informações sobre o sistema de cargos
        if (string.IsNullOrWhiteSpace(Config.ApiUrl))
        {
            Console.WriteLine("[Brics] ⚠ Sistema de Cargos: Configure 'api_url' no arquivo de configuração");
        }
        else
        {
            Console.WriteLine($"[Brics] Sistema de Cargos: ATIVO");
            Console.WriteLine($"[Brics] API URL: {Config.ApiUrl}");
            Console.WriteLine($"[Brics] Atualização: Manual (!vips ou css_cargo_update)");
            
            // Carrega dados imediatamente ao iniciar
            Task.Run(async () => await _cargoManager!.UpdateRanksFromApi());
        }

        // Informações sobre o sistema MIX
        if (_matchManager != null)
        {
            Console.WriteLine($"[Brics] Sistema MIX: ATIVO");
            Console.WriteLine($"[Brics] Endpoint: {Config.MatchApiUrl}");
            Console.WriteLine($"[Brics] Jogadores necessários: {Config.MinPlayersReady}");
            Console.WriteLine($"[Brics] Comando: !mix (jogadores prontos)");
            Console.WriteLine($"[Brics] Comando: !falta (ver quem falta)");
        }
        else
        {
            Console.WriteLine("[Brics] ⚠ Sistema MIX: Configure 'match_api_url' no arquivo de configuração");
        }

        Console.WriteLine($"[Brics] Sistema Demo: {(Config.DemoEnabled ? "ATIVO" : "INATIVO")}");
        Console.WriteLine($"[Brics] Demo auto record: {(Config.DemoAutoRecord ? "ATIVO" : "INATIVO")}");
        Console.WriteLine($"[Brics] Demo storage local: {(Config.DemoServerStorageEnabled ? "ATIVO" : "INATIVO")} (max {Config.DemoServerStorageMaxFiles})");
        if (!string.IsNullOrWhiteSpace(Config.DemoApiUrl))
            Console.WriteLine($"[Brics] Demo API URL: {Config.DemoApiUrl}");

        Console.WriteLine("[Brics] ========================================");
        Console.WriteLine("[Brics] Plugin carregado com sucesso!");
        Console.WriteLine("[Brics] ========================================");
    }

    private void LoadEmbeddedConfig()
    {
        Config = BricsCvars.CreateConfig();
        Console.WriteLine("[Brics] Configuracao embutida carregada");
        Console.WriteLine($"[Brics] Config api_url: {(string.IsNullOrWhiteSpace(Config.ApiUrl) ? "VAZIA" : Config.ApiUrl)}");
        Console.WriteLine($"[Brics] Config match_api_url: {(string.IsNullOrWhiteSpace(Config.MatchApiUrl) ? "VAZIA" : Config.MatchApiUrl)}");
    }

    /// <summary>
    /// Inicializa todos os managers
    /// </summary>
    private void InitializeManagers()
    {
        Console.WriteLine("[Brics] [Init] Inicializando Managers...");

        // Welcome Manager
        _welcomeManager = new WelcomeManager(
            Config.Enabled,
            Config.MensagemBoasVindas,
            Config.MostrarNoChat,
            Config.MostrarNoCentro,
            Config.CorMensagem
        );
        Console.WriteLine("[Brics] [Init] ✓ WelcomeManager inicializado");

        // Cargo Manager (sempre inicializa)
        _cargoManager = new CargoManager(this, Config.ApiUrl, Config.ApiToken);
        Console.WriteLine("[Brics] [Init] ✓ CargoManager inicializado");

        // Chat Manager (depende do Cargo Manager)
        _chatManager = new ChatManager(_cargoManager);
        Console.WriteLine("[Brics] [Init] ✓ ChatManager inicializado");

        // Skin Manager (depende do Cargo Manager)
        _skinManager = new SkinManager(_cargoManager);
        Console.WriteLine("[Brics] [Init] ✓ SkinManager inicializado");

        _playerDisciplineManager = new PlayerDisciplineManager();
        Console.WriteLine("[Brics] [Init] ✓ PlayerDisciplineManager inicializado");

        var rankApiClient = new RankApiClient(Config.RankApiUrl, Config.RankApiToken, Path.Combine(ModuleDirectory, "rank_failed"));
        _rankStatsManager = new RankStatsManager(rankApiClient, Config.RankEnabled);
        Console.WriteLine($"[Brics] [Init] RankStatsManager inicializado: {(Config.RankEnabled ? "ativo" : "inativo")}");

        var noShowReporter = new NoShowReporter(Config.NoShowEnabled, Config.NoShowApiUrl, Config.RankApiToken, Path.Combine(ModuleDirectory, "no_show_failed"));
        Console.WriteLine($"[Brics] [Init] NoShowReporter inicializado: {(Config.NoShowEnabled ? "ativo" : "inativo")}");

        _demoStorageManager = new DemoStorageManager(this, Config);
        Console.WriteLine($"[Brics] [Init] DemoStorageManager inicializado: {(Config.DemoServerStorageEnabled ? "ativo" : "inativo")}");

        _demoManager = new DemoManager(this, Config, _demoStorageManager);
        Console.WriteLine($"[Brics] [Init] DemoManager inicializado: {(Config.DemoEnabled ? "ativo" : "inativo")}");

        // Match Manager (MIX System)
        if (!string.IsNullOrWhiteSpace(Config.MatchApiUrl))
        {
            _matchManager = new MatchManager(this, Config.MatchApiUrl, Config.MatchApiToken, Config.MinPlayersReady, noShowReporter);
            Console.WriteLine($"[Brics] [Init] ✓ MatchManager inicializado");
            Console.WriteLine($"[Brics] [Init] API MIX: {Config.MatchApiUrl}");
            Console.WriteLine($"[Brics] [Init] Jogadores necessários: {Config.MinPlayersReady}");
        }
        else
        {
            Console.WriteLine("[Brics] [Init] ⊗ MatchManager não inicializado (match_api_url não configurada)");
        }

        // Warmup Manager (Sistema de Aquecimento - sempre ativo com MIX)
        if (_matchManager != null)
        {
            _warmupManager = new WarmupManager(this);
            Console.WriteLine($"[Brics] [Init] ✓ WarmupManager inicializado");
            
            // Conecta o MatchManager ao WarmupManager para exibir lista de faltando
            _warmupManager.SetMatchManager(_matchManager);
            
            // Before Knife Round Manager
            _beforeKnifeRoundManager = new BeforeKnifeRoundManager(this, _warmupManager);
            Console.WriteLine($"[Brics] [Init] ✓ BeforeKnifeRoundManager inicializado");

            // Knife Round Manager
            _knifeRoundManager = new KnifeRoundManager(this);
            Console.WriteLine($"[Brics] [Init] ✓ KnifeRoundManager inicializado");

            // Match Round Live Manager
            _matchRoundLiveManager = new MatchRoundLiveManager(this, _rankStatsManager, Config.DemoAutoRecord ? _demoManager : null);
            Console.WriteLine($"[Brics] [Init] ✓ MatchRoundLiveManager inicializado");

            // Conecta LiveManager ao KnifeRoundManager
            _knifeRoundManager.SetLiveManager(_matchRoundLiveManager);

            if (_matchManager is MatchManager readyMatchManager)
            {
                readyMatchManager.SetOnMatchReadyCallback(config =>
                {
                    if (_beforeKnifeRoundManager != null && _knifeRoundManager != null)
                        _beforeKnifeRoundManager.PrepareAndStart(config, _knifeRoundManager.StartKnifeRound);
                });
            }
        }
        else
        {
            Console.WriteLine("[Brics] [Init] ⊗ WarmupManager não inicializado (requer MatchManager ativo)");
        }

        // Verifica se a API não está configurada
        if (string.IsNullOrWhiteSpace(Config.ApiUrl))
        {
            Console.WriteLine("[Brics] [Init] ⊗ CargoManager não inicializado (API não configurada)");
            Console.WriteLine("[Brics] [Init] ⊗ ChatManager não inicializado (depende do CargoManager)");
            Console.WriteLine("[Brics] [Init] ⊗ AutoUpdateManager não inicializado (depende do CargoManager)");
        }
    }

    /// <summary>
    /// Inicializa todos os módulos de comandos
    /// </summary>
    private void InitializeCommands()
    {
        Console.WriteLine("[Brics] [Init] Inicializando Commands...");

        // Map Commands
        var mapCommands = new MapCommands(this, _cargoManager);
        Console.WriteLine("[Brics] [Init] ✓ MapCommands inicializado");

        // Cargo Commands
        var cargoCommands = new CargoCommands(_cargoManager);
        Console.WriteLine("[Brics] [Init] ✓ CargoCommands inicializado");

        // System Commands
        _systemCommands = new SystemCommands(_welcomeManager!, ReloadConfiguration);
        Console.WriteLine("[Brics] [Init] ✓ SystemCommands inicializado");

        // Match Commands
        _chatCommandRouter = new ChatCommandRouter(
            _skinManager,
            mapCommands,
            cargoCommands,
            new MixCommands(_matchManager),
            new FaltaCommands(_matchManager),
            new StartCommands(_matchManager, _cargoManager),
            new HelpCommands(_cargoManager),
            new CancelarCommands(_matchManager, _cargoManager, _warmupManager, _knifeRoundManager, _matchRoundLiveManager),
            new RrCommands(_knifeRoundManager),
            new FrrCommands(_beforeKnifeRoundManager, _cargoManager),
            new PauseCommands(_cargoManager),
            new SideChoiceCommands(_knifeRoundManager),
            new PlayerDisciplineCommands(_playerDisciplineManager, _cargoManager),
            _chatManager
        );
        Console.WriteLine("[Brics] [Init] ✓ MatchCommands inicializado");
        AddCommand("css_demostart", "Inicia manualmente a gravacao CSTV/GOTV", OnDemoStartCommand);
        AddCommand("css_demostop", "Para a gravacao CSTV/GOTV atual", OnDemoStopCommand);
        AddCommand("css_demostatus", "Mostra o estado da gravacao CSTV/GOTV", OnDemoStatusCommand);
        Console.WriteLine("[Brics] [Init] Demo commands inicializados");
    }

    /// <summary>
    /// Registra todos os listeners
    /// </summary>
    private void RegisterListeners()
    {
        Console.WriteLine("[Brics] [Init] Registrando Listeners...");

        // Listener de conexão
        RegisterListener<Listeners.OnClientConnected>(OnClientConnected);
        Console.WriteLine("[Brics] [Init] ✓ OnClientConnected registrado");

        // Listener de desconexão (para repor bots no warmup)
        RegisterListener<Listeners.OnClientDisconnect>(OnClientDisconnect);
        Console.WriteLine("[Brics] [Init] ✓ OnClientDisconnect registrado");

        // Event handler de conexão completa
        RegisterEventHandler<EventPlayerConnectFull>(OnPlayerConnectFull);
        Console.WriteLine("[Brics] [Init] ✓ EventPlayerConnectFull registrado");

        // Listeners de chat
        AddCommandListener("say", OnPlayerSay);
        AddCommandListener("say_team", OnPlayerSayTeam);
        AddCommandListener("chooseteam", OnTeamMenuCommand);
        AddCommandListener("jointeam", OnTeamMenuCommand);
        Console.WriteLine("[Brics] [Init] ✓ Chat Listeners registrados");

        // Listener de mapa (para knife round após changelevel)
        RegisterListener<Listeners.OnMapStart>(OnMapStart);
        Console.WriteLine("[Brics] [Init] ✓ OnMapStart registrado");

        // Eventos de round e time (para knife round)
        RegisterEventHandler<EventRoundEnd>(OnRoundEnd);
        RegisterEventHandler<EventCsWinPanelMatch>(OnMatchEnd);
        RegisterEventHandler<EventRoundStart>(OnRoundStart);
        RegisterEventHandler<EventPlayerDeath>(OnPlayerDeath);
        RegisterEventHandler<EventPlayerHurt>(OnPlayerHurt);
        RegisterEventHandler<EventBombPlanted>(OnBombPlanted);
        RegisterEventHandler<EventBombDefused>(OnBombDefused);
        RegisterEventHandler<EventPlayerTeam>(OnPlayerTeam);
        RegisterEventHandler<EventPlayerSpawn>(OnPlayerSpawn);
        Console.WriteLine("[Brics] [Init] ✓ EventRoundEnd, EventRoundStart e EventPlayerTeam registrados");

        // Intercepta compras para bloquear utilitários no aquecimento
        RegisterEventHandler<EventItemPurchase>(OnItemPurchase);
        Console.WriteLine("[Brics] [Init] ✓ EventItemPurchase registrado");
    }

    /// <summary>
    /// Evento quando jogador se conecta
    /// </summary>
    private void OnClientConnected(int playerSlot)
    {
        _playerConnectionManager?.OnClientConnected(playerSlot);
    }

    /// <summary>
    /// Evento quando jogador completa a conexao
    /// </summary>
    private HookResult OnPlayerConnectFull(EventPlayerConnectFull @event, GameEventInfo info)
    {
        return _playerConnectionManager?.OnPlayerConnectFull(@event) ?? HookResult.Continue;
    }

    /// <summary>
    /// Listener quando jogador desconecta
    /// </summary>
    private void OnClientDisconnect(int playerSlot)
    {
        _playerConnectionManager?.OnClientDisconnect(playerSlot);
    }

    /// <summary>
    /// Listener para comando "say" (chat global)
    /// </summary>
    private HookResult OnPlayerSay(CCSPlayerController? player, CommandInfo commandInfo)
    {
        return ProcessChatMessage(player, commandInfo, false);
    }

    /// <summary>
    /// Listener para comando "say_team" (chat de time)
    /// </summary>
    private HookResult OnPlayerSayTeam(CCSPlayerController? player, CommandInfo commandInfo)
    {
        return ProcessChatMessage(player, commandInfo, true);
    }

    /// <summary>
    /// Processa mensagens de chat
    /// </summary>
    private HookResult ProcessChatMessage(CCSPlayerController? player, CommandInfo commandInfo, bool isTeamChat)
    {
        if (player == null || !player.IsValid || player.IsBot)
            return HookResult.Continue;

        return _chatCommandRouter?.Process(player, commandInfo, isTeamChat) ?? HookResult.Continue;
    }

    /// <summary>
    /// Bloqueia o menu de troca de time quando os times da partida ja foram definidos.
    /// </summary>
    private HookResult OnTeamMenuCommand(CCSPlayerController? player, CommandInfo commandInfo)
    {
        return _gameEventManager?.OnTeamMenuCommand(player) ?? HookResult.Continue;
    }
    /// <summary>
    /// Recarrega a configuração do plugin
    /// </summary>
    private void ReloadConfiguration()
    {
        Console.WriteLine("[Brics] Configuracao embutida no plugin. Altere Cvars/BricsCvars.cs e recompile a DLL.");
    }

    /// <summary>
    /// Chamado quando um novo mapa carrega — detecta se há knife round pendente
    /// </summary>
    private void OnMapStart(string mapName)
    {
        _currentMapName = mapName;
        _matchMapFlowManager?.OnMapStart(mapName);
    }

    public void StartDemoRecording(string? matchId = null, string? mapName = null)
    {
        _demoManager?.StartDemo(matchId, mapName ?? _currentMapName);
    }

    public void StopDemoRecording()
    {
        _demoManager?.StopDemo();
    }

    private void OnDemoStartCommand(CCSPlayerController? player, CommandInfo commandInfo)
    {
        if (!CanUseAdminCommand(player))
        {
            RespondToDemoCommand(player, commandInfo, "Apenas administradores podem usar este comando!");
            return;
        }

        if (_demoManager == null)
        {
            RespondToDemoCommand(player, commandInfo, "DemoManager nao esta inicializado.");
            return;
        }

        if (_demoManager.IsRecording)
        {
            RespondToDemoCommand(player, commandInfo, $"Ja esta gravando: {_demoManager.CurrentDemoName}");
            return;
        }

        var matchId = commandInfo.ArgCount > 1 ? commandInfo.GetArg(1) : _matchManager?.GetCurrentMix()?.MatchId.ToString();
        var mapName = commandInfo.ArgCount > 2 ? commandInfo.GetArg(2) : _currentMapName;

        _demoManager.StartDemo(matchId, mapName);
        RespondToDemoCommand(player, commandInfo, _demoManager.IsRecording
            ? $"Gravacao iniciada: {_demoManager.CurrentDemoName}"
            : "Nao foi possivel iniciar a gravacao. Verifique o console.");
    }

    private void OnDemoStopCommand(CCSPlayerController? player, CommandInfo commandInfo)
    {
        if (!CanUseAdminCommand(player))
        {
            RespondToDemoCommand(player, commandInfo, "Apenas administradores podem usar este comando!");
            return;
        }

        if (_demoManager == null || !_demoManager.IsRecording)
        {
            RespondToDemoCommand(player, commandInfo, "Nenhuma demo esta em gravacao.");
            return;
        }

        var demoName = _demoManager.CurrentDemoName;
        _demoManager.StopDemo();
        RespondToDemoCommand(player, commandInfo, $"Gravacao parada: {demoName}");
    }

    private void OnDemoStatusCommand(CCSPlayerController? player, CommandInfo commandInfo)
    {
        if (!CanUseAdminCommand(player))
        {
            RespondToDemoCommand(player, commandInfo, "Apenas administradores podem usar este comando!");
            return;
        }

        if (_demoManager?.IsRecording == true)
            RespondToDemoCommand(player, commandInfo, $"Gravando: {_demoManager.CurrentDemoName}");
        else
            RespondToDemoCommand(player, commandInfo, "Nao esta gravando demo.");
    }

    private bool CanUseAdminCommand(CCSPlayerController? player)
    {
        if (player == null)
            return true;

        if (!player.IsValid)
            return false;

        if (_cargoManager == null)
            return false;

        var cargoId = _cargoManager.GetPlayerRank(player.SteamID.ToString());
        return cargoId == 3 || cargoId == 4 || cargoId == 6;
    }

    private static void RespondToDemoCommand(CCSPlayerController? player, CommandInfo commandInfo, string message)
    {
        if (player != null && player.IsValid)
            player.PrintToChat($" {ChatColors.Gold}[Demo]{ChatColors.Default} {message}");
        else
            commandInfo.ReplyToCommand($"[Brics] [Demo] {message}");
    }

    /// <summary>
    /// Evento de fim de round — detecta vencedor do knife round
    /// </summary>
    private HookResult OnRoundEnd(EventRoundEnd @event, GameEventInfo info)
    {
        return _gameEventManager?.OnRoundEnd(@event) ?? HookResult.Continue;
    }

    private HookResult OnMatchEnd(EventCsWinPanelMatch @event, GameEventInfo info)
    {
        return _gameEventManager?.OnMatchEnd() ?? HookResult.Continue;
    }

    /// <summary>
    /// Intercepta compras — bloqueia utilitários durante o aquecimento
    /// </summary>
    private HookResult OnItemPurchase(EventItemPurchase @event, GameEventInfo info)
    {
        return _gameEventManager?.OnItemPurchase(@event, info) ?? HookResult.Continue;
    }

    /// <summary>
    /// Evento de início de round — notifica o LiveManager
    /// </summary>
    private HookResult OnRoundStart(EventRoundStart @event, GameEventInfo info)
    {
        return _gameEventManager?.OnRoundStart() ?? HookResult.Continue;
    }

    private HookResult OnPlayerDeath(EventPlayerDeath @event, GameEventInfo info)
    {
        return _gameEventManager?.OnPlayerDeath(@event) ?? HookResult.Continue;
    }

    private HookResult OnPlayerHurt(EventPlayerHurt @event, GameEventInfo info)
    {
        return _gameEventManager?.OnPlayerHurt(@event) ?? HookResult.Continue;
    }

    private HookResult OnBombPlanted(EventBombPlanted @event, GameEventInfo info)
    {
        return _gameEventManager?.OnBombPlanted(@event) ?? HookResult.Continue;
    }

    private HookResult OnBombDefused(EventBombDefused @event, GameEventInfo info)
    {
        return _gameEventManager?.OnBombDefused(@event) ?? HookResult.Continue;
    }

    /// <summary>
    /// Evento de mudança de time — enforça times durante knife round
    /// </summary>
    private HookResult OnPlayerTeam(EventPlayerTeam @event, GameEventInfo info)
    {
        return _gameEventManager?.OnPlayerTeam(@event) ?? HookResult.Continue;
    }

    private HookResult OnPlayerSpawn(EventPlayerSpawn @event, GameEventInfo info)
    {
        return _warmupManager?.OnPlayerSpawn(@event) ?? HookResult.Continue;
    }
    /// <summary>
    /// Descarrega o plugin
    /// </summary>
    public override void Unload(bool hotReload)
    {
        Console.WriteLine("[Brics] ========================================");
        Console.WriteLine("[Brics] Descarregando plugin...");
        Console.WriteLine("[Brics] ========================================");
        Console.WriteLine("[Brics] Plugin descarregado com sucesso!");
    }
}
