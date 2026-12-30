using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Commands;
using CounterStrikeSharp.API.Modules.Utils;
using Brics.Cvars;
using Brics.Managers;
using Brics.Commands;
using Brics.Models;
using Brics.Services;
using System.Text.Json;

namespace Brics;

/// <summary>
/// Configuração do plugin Brics
/// </summary>
public class BricsConfig
{
    public bool Enabled { get; set; } = BricsCvars.Enabled;

    public string MensagemBoasVindas { get; set; } = BricsCvars.MensagemBoasVindas;

    public bool MostrarNoChat { get; set; } = BricsCvars.MostrarNoChat;

    public bool MostrarNoCentro { get; set; } = BricsCvars.MostrarNoCentro;

    public string CorMensagem { get; set; } = BricsCvars.CorMensagem;

    public string ApiUrl { get; set; } = BricsCvars.ApiUrl;

    public string ApiToken { get; set; } = BricsCvars.ApiToken;

    public string MatchApiUrl { get; set; } = BricsCvars.MatchApiUrl;

    public string MatchApiToken { get; set; } = BricsCvars.MatchApiToken;

    public string BackendBaseUrl { get; set; } = BricsCvars.BackendBaseUrl;
    public long ServerId { get; set; } = BricsCvars.ServerId;
    public string RoomCloseApiToken { get; set; } = BricsCvars.RoomCloseApiToken;

    public int MinPlayersReady { get; set; } = BricsCvars.MinPlayersReady;

    public bool RankEnabled { get; set; } = BricsCvars.RankEnabled;

    public string RankApiUrl { get; set; } = BricsCvars.RankApiUrl;

    public string RankApiToken { get; set; } = BricsCvars.RankApiToken;

    public bool DemoEnabled { get; set; } = BricsCvars.DemoEnabled;

    public string DemoApiUrl { get; set; } = BricsCvars.DemoApiUrl;

    public string DemoApiToken { get; set; } = BricsCvars.DemoApiToken;

    public bool DemoAutoRecord { get; set; } = BricsCvars.DemoAutoRecord;

    public string DemoFolder { get; set; } = BricsCvars.DemoFolder;

    // Musicas MVP (a URL base e o token sao reutilizados do backend MIX)
    public bool MvpMusicEnabled { get; set; } = BricsCvars.MvpMusicEnabled;
    public bool MvpMusicChatMessages { get; set; } = BricsCvars.MvpMusicChatMessages;
    public bool MvpMusicSuppressDefaultMusic { get; set; } = BricsCvars.MvpMusicSuppressDefaultMusic;
    public bool MvpMusicKeepDefaultWhenNoSelection { get; set; } = BricsCvars.MvpMusicKeepDefaultWhenNoSelection;
    public string MvpMusicPageUrl { get; set; } = BricsCvars.MvpMusicPageUrl;
    public float MvpMusicRefreshIntervalSeconds { get; set; } = BricsCvars.MvpMusicRefreshIntervalSeconds;
    public bool MvpMusicDiagnosticLogs { get; set; } = BricsCvars.MvpMusicDiagnosticLogs;

    // Live Match State (POST /sala/live-state)
    public bool LiveMatchEnabled { get; set; } = BricsCvars.LiveMatchEnabled;
    public string LiveMatchApiUrl { get; set; } = BricsCvars.LiveMatchApiUrl;
    public string LiveMatchApiToken { get; set; } = BricsCvars.LiveMatchApiToken;
    public int LiveMatchSyncIntervalSeconds { get; set; } = BricsCvars.LiveMatchSyncIntervalSeconds;
    public int LiveMatchTimeoutSeconds { get; set; } = BricsCvars.LiveMatchTimeoutSeconds;
    public int LiveMatchMaxRetries { get; set; } = BricsCvars.LiveMatchMaxRetries;
    public bool LiveMatchDebug { get; set; } = BricsCvars.LiveMatchDebug;
}

/// <summary>
/// Plugin principal Brics - Coordena todos os módulos
/// </summary>
public class Brics : BasePlugin
{
    public override string ModuleName => "Brics";
    public override string ModuleVersion => "2.4.10";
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
    private MatchMapFlowManager? _matchMapFlowManager;
    private PlayerConnectionManager? _playerConnectionManager;
    private GameEventManager? _gameEventManager;
    private RoomCloseManager? _roomCloseManager;
    private MvpMusicModule? _mvpMusicModule;
    private ILiveMatchStateManager? _liveMatchStateManager;
    private ServerSelectionStore? _serverSelectionStore;
    private string? _currentMapName;

    // Commands
    private SystemCommands? _systemCommands;
    private ChatCommandRouter? _chatCommandRouter;

    public override void Load(bool hotReload)
    {
        Console.WriteLine("[Brics] ========================================");
        Console.WriteLine($"[Brics] Iniciando plugin Brics v{ModuleVersion} (Sistema MIX)");
        Console.WriteLine($"[Brics] DLL carregada: {ModulePath}");
        Console.WriteLine("[Brics] ========================================");

        LoadEmbeddedConfig();
        GameplayBotManager.EnsureCompetitiveServerConfig();

        // Inicializa os Managers
        InitializeManagers();
        _matchMapFlowManager = new MatchMapFlowManager(this, _matchManager, _warmupManager, _liveMatchStateManager);
        _playerConnectionManager = new PlayerConnectionManager(this, _welcomeManager, _cargoManager, _warmupManager, _matchManager, _mvpMusicModule, _liveMatchStateManager);
        _gameEventManager = new GameEventManager(this, _matchManager, _knifeRoundManager, _matchRoundLiveManager, _warmupManager, _rankStatsManager, _roomCloseManager, _mvpMusicModule, _liveMatchStateManager);

        // Inicializa os Commands
        InitializeCommands();

        // Registra os listeners
        RegisterListeners();

        // Informações sobre configuração
        Console.WriteLine("[Brics] Configuração interna: Cvars/BricsCvars.cs");
        Console.WriteLine("[Brics] Para alterar valores, edite BricsCvars.cs e recompile a DLL");

        // Informações sobre o sistema de cargos
        if (string.IsNullOrWhiteSpace(Config.ApiUrl))
        {
            Console.WriteLine("[Brics] ⚠ Sistema de Cargos: Configure 'ApiUrl' em Cvars/BricsCvars.cs");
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
            Console.WriteLine(Config.ServerId > 0
                ? $"[Brics] Servidor MIX selecionado: #{Config.ServerId} | Endpoint: {Config.MatchApiUrl}"
                : "[Brics] Servidor MIX nao selecionado. Use !addserver <numero> com cargo 3 ou 6.");
            Console.WriteLine($"[Brics] Jogadores necessários: {Config.MinPlayersReady}");
            Console.WriteLine($"[Brics] Inicio automatico por jogadores conectados: ATIVO");
            Console.WriteLine($"[Brics] Comando: !falta (ver quem falta conectar)");
        }
        else
        {
            Console.WriteLine("[Brics] ⚠ Sistema MIX: Configure 'MatchApiUrl' em Cvars/BricsCvars.cs");
        }

        Console.WriteLine($"[Brics] Sistema Demo: {(Config.DemoEnabled ? "ATIVO" : "INATIVO")}");
        Console.WriteLine($"[Brics] Demo auto record: {(Config.DemoAutoRecord ? "ATIVO" : "INATIVO")}");
        Console.WriteLine($"[Brics] Pasta das demos: counterstrikesharp/data/{Config.DemoFolder}");
        if (!string.IsNullOrWhiteSpace(Config.DemoApiUrl))
            Console.WriteLine($"[Brics] Demo API URL: {Config.DemoApiUrl}");

        Console.WriteLine($"[Brics] Sistema MVP Music: {(Config.MvpMusicEnabled ? "ATIVO" : "INATIVO")}");
        Console.WriteLine($"[BRICS] [LIVE STATE] Sistema ao vivo: {(Config.LiveMatchEnabled ? "ATIVO" : "INATIVO")} | intervalo={Config.LiveMatchSyncIntervalSeconds}s | timeout={Config.LiveMatchTimeoutSeconds}s | retries={Config.LiveMatchMaxRetries}");

        Console.WriteLine("[Brics] ========================================");
        Console.WriteLine("[Brics] Plugin carregado com sucesso!");
        Console.WriteLine("[Brics] ========================================");
    }

    private void LoadEmbeddedConfig()
    {
        Config = BricsCvars.CreateConfig();
        try
        {
            _serverSelectionStore = new ServerSelectionStore();
            var persistedServerId = _serverSelectionStore.Load();
            if (persistedServerId.HasValue)
            {
                Config.ServerId = persistedServerId.Value;
                Config.MatchApiUrl = $"{Config.BackendBaseUrl.TrimEnd('/')}/sala/partida-id-{Config.ServerId}";
                Console.WriteLine($"[Brics] [Server] Selecao restaurada: servidor #{Config.ServerId} em {_serverSelectionStore.FilePath}");
            }
            else if (Config.ServerId <= 0)
            {
                Config.MatchApiUrl = string.Empty;
                Console.WriteLine($"[Brics] [Server] Nenhum servidor selecionado; arquivo esperado: {_serverSelectionStore.FilePath}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Brics] [Server] Falha ao inicializar persistencia da selecao: {ex.Message}");
        }
        Console.WriteLine("[Brics] Configuração interna carregada de Cvars/BricsCvars.cs");
        ApplyOptionalLiveMatchJsonConfig();
    }

    /// <summary>
    /// Inicializa todos os managers
    /// </summary>
    private void InitializeManagers()
    {
        Console.WriteLine("[Brics] [Init] Inicializando Managers...");

        _roomCloseManager = new RoomCloseManager(Config.BackendBaseUrl, Config.RoomCloseApiToken,
            Path.Combine(ModuleDirectory, "room_close_outbox"));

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

        _demoManager = new DemoManager(this, Config);
        Console.WriteLine($"[Brics] [Init] DemoManager inicializado: {(Config.DemoEnabled ? "ativo" : "inativo")}");

        _mvpMusicModule = new MvpMusicModule(this, Config, _cargoManager);
        Console.WriteLine($"[Brics] [Init] MvpMusicModule inicializado: {(Config.MvpMusicEnabled ? "ativo" : "inativo")}");

        var liveMatchOptions = new LiveMatchConfigOptions(
            Enabled: Config.LiveMatchEnabled,
            ApiUrl: BricsCvars.BuildLiveMatchApiUrl(Config.LiveMatchApiUrl, Config.BackendBaseUrl),
            ApiToken: Config.LiveMatchApiToken,
            SyncIntervalSeconds: Config.LiveMatchSyncIntervalSeconds,
            TimeoutSeconds: Config.LiveMatchTimeoutSeconds,
            MaxRetries: Config.LiveMatchMaxRetries,
            Debug: Config.LiveMatchDebug);
        ILiveMatchApiClient? liveMatchApiClient = liveMatchOptions.Enabled
            ? new LiveMatchApiClient(liveMatchOptions, Path.Combine(ModuleDirectory, "live_state_failed"))
            : null;
        _liveMatchStateManager = new LiveMatchStateManager(
            liveMatchOptions,
            liveMatchApiClient,
            _rankStatsManager,
            new Cs2LiveMatchGameStateProvider(this),
            Path.Combine(ModuleDirectory, "live_state_seq"));

        // Match Manager (MIX System)
        if (!string.IsNullOrWhiteSpace(Config.BackendBaseUrl))
        {
            _matchManager = new MatchManager(this, Config.BackendBaseUrl, Config.MatchApiToken, Config.MinPlayersReady, Config.ServerId);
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
            _beforeKnifeRoundManager = new BeforeKnifeRoundManager(this, _warmupManager, _liveMatchStateManager, _matchManager);
            Console.WriteLine($"[Brics] [Init] ✓ BeforeKnifeRoundManager inicializado");

            // Knife Round Manager
            _knifeRoundManager = new KnifeRoundManager(this);
            Console.WriteLine($"[Brics] [Init] ✓ KnifeRoundManager inicializado");

            // Match Round Live Manager
            _matchRoundLiveManager = new MatchRoundLiveManager(this, _rankStatsManager, Config.DemoAutoRecord ? _demoManager : null, _liveMatchStateManager, _matchManager);
            Console.WriteLine($"[Brics] [Init] ✓ MatchRoundLiveManager inicializado");

            // Conecta LiveManager ao KnifeRoundManager
            _knifeRoundManager.SetLiveManager(_matchRoundLiveManager);

            if (_matchManager is MatchManager readyMatchManager)
            {
                readyMatchManager.SetOnMatchLoadedCallback(mix =>
                {
                    _liveMatchStateManager?.OnMatchLoaded(mix, _currentMapName);
                });

                readyMatchManager.SetOnMatchReadyCallback(config =>
                {
                    if (_beforeKnifeRoundManager != null && _knifeRoundManager != null)
                        _beforeKnifeRoundManager.PrepareAndStart(config, _knifeRoundManager.StartKnifeRound);
                });

                readyMatchManager.SetOnMatchReplacementCallback((previousMatchId, newMatchId) =>
                {
                    _liveMatchStateManager?.QueueMatchCancelled($"substituida por #{newMatchId}");
                    if (_rankStatsManager?.IsTracking == true)
                    {
                        Console.WriteLine("[Brics] [Ranks] Enviando estatisticas parciais antes de substituir a partida");
                        _ = _rankStatsManager.FinishAndSendAsync();
                    }

                    MatchResetManager.ResetToInitialState(
                        _matchManager,
                        _warmupManager,
                        _knifeRoundManager,
                        _matchRoundLiveManager,
                        $"Nova partida #{newMatchId} substituiu a partida #{previousMatchId}",
                        announce: false,
                        demoFinalizationTimeout: TimeSpan.FromSeconds(10));
                    _liveMatchStateManager?.OnMatchReset();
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
        _systemCommands = new SystemCommands(_welcomeManager!, ShowConfigurationInstructions);
        RegisterAllAttributes(_systemCommands);
        Console.WriteLine("[Brics] [Init] ✓ SystemCommands inicializado");

        // Match Commands
        _chatCommandRouter = new ChatCommandRouter(
            _skinManager,
            mapCommands,
            cargoCommands,
            new ServerSelectionCommands(_matchManager, _cargoManager, _serverSelectionStore ?? new ServerSelectionStore()),
            new TiCommands(_cargoManager),
            new FaltaCommands(_matchManager),
            new StartCommands(_matchManager, _cargoManager),
            new HelpCommands(_cargoManager),
            new CancelarCommands(_matchManager, _cargoManager, _warmupManager, _knifeRoundManager, _matchRoundLiveManager, _rankStatsManager, _liveMatchStateManager),
            new RrCommands(_knifeRoundManager),
            new FrrCommands(_beforeKnifeRoundManager, _cargoManager),
            new PauseCommands(_cargoManager, _liveMatchStateManager),
            new SideChoiceCommands(_knifeRoundManager),
            new PlayerDisciplineCommands(_playerDisciplineManager, _cargoManager),
            new RestrictedUtilityCommands(_cargoManager, _matchManager),
            _chatManager,
            new FecharSalaCommands(_matchManager, _cargoManager, _roomCloseManager),
            _mvpMusicModule
        );
        Console.WriteLine("[Brics] [Init] ✓ MatchCommands inicializado");
        AddCommand("css_demostart", "Inicia manualmente a gravacao CSTV/GOTV", OnDemoStartCommand);
        AddCommand("css_demostop", "Para a gravacao CSTV/GOTV atual", OnDemoStopCommand);
        AddCommand("css_demostatus", "Mostra o estado da gravacao CSTV/GOTV", OnDemoStatusCommand);
        AddCommand("css_roomclose_retry", "Retoma entrega suspensa: <matchid> <servidor_id> (console)", OnRoomCloseRetryCommand);
        AddCommand("css_roomclose_status", "Diagnostico do emissor: [matchid servidor_id] (console)", OnRoomCloseStatusCommand);
        AddCommand("brics_live_status", "Mostra diagnostico da sincronizacao ao vivo (console)", OnLiveStatusCommand);
        AddCommand("brics_live_sync", "Solicita sincronizacao manual do placar ao vivo (console)", OnLiveSyncCommand);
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
        RegisterListener<Listeners.OnServerPrecacheResources>(OnServerPrecacheResources);
        Console.WriteLine("[Brics] [Init] Precache do som MVP registrado");
        RegisterListener<Listeners.OnMapStart>(OnMapStart);
        Console.WriteLine("[Brics] [Init] ✓ OnMapStart registrado");
        RegisterListener<Listeners.OnMapEnd>(OnMapEnd);
        Console.WriteLine("[Brics] [Init] ✓ OnMapEnd registrado");

        // Eventos de round e time (para knife round)
        RegisterEventHandler<EventRoundEnd>(OnRoundEnd);
        // Pre permite definir Nomusic antes de o CS2 decidir tocar a musica MVP nativa.
        RegisterEventHandler<EventRoundMvp>(OnRoundMvp, HookMode.Pre);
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

    private void OnServerPrecacheResources(ResourceManifest manifest)
    {
        // O arquivo mantem o nome padrao do addon para ser registrado pelo
        // Source 2 antes de qualquer EmitSound do modulo MVP.
        manifest.AddResource("soundevents/soundevents_addon.vsndevts");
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
    /// Mostra onde alterar a configuração interna do plugin.
    /// </summary>
    private string ShowConfigurationInstructions()
    {
        Console.WriteLine("[Brics] A configuração está embutida na DLL.");
        Console.WriteLine("[Brics] Altere Cvars/BricsCvars.cs, recompile e substitua a DLL no servidor.");
        return "Configuração interna: altere Cvars/BricsCvars.cs, recompile e substitua a DLL.";
    }

    /// <summary>
    /// Chamado quando um novo mapa carrega — detecta se há knife round pendente
    /// </summary>
    private void OnMapStart(string mapName)
    {
        _currentMapName = mapName;
        GameplayBotManager.ConfigureNoGameplayBots("inicio do mapa");
        GameplayBotManager.SchedulePostMapEnforcement(this, "pos-config do mapa");
        _matchMapFlowManager?.OnMapStart(mapName);
    }

    private void OnMapEnd()
    {
        _knifeRoundManager?.CancelKnifeRound();
        _demoManager?.StopDemo("fim ou troca de mapa");
        _matchRoundLiveManager?.StopLive();
    }

    private void ApplyOptionalLiveMatchJsonConfig()
    {
        try
        {
            var jsonPath = Path.Combine(ModuleDirectory, "live-match.json");
            if (!File.Exists(jsonPath))
                return;

            using var document = JsonDocument.Parse(File.ReadAllText(jsonPath));
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return;

            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BRICS_LIVE_MATCH_ENABLED")) &&
                TryGetBool(root, "LiveMatchEnabled", out var enabled))
                Config.LiveMatchEnabled = enabled;

            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BRICS_LIVE_STATE_API_URL")) &&
                TryGetString(root, "LiveMatchApiUrl", out var apiUrl))
                Config.LiveMatchApiUrl = apiUrl;

            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BRICS_LIVE_STATE_API_TOKEN")) &&
                string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BRICS_MATCH_API_TOKEN")) &&
                TryGetString(root, "LiveMatchApiToken", out var apiToken) &&
                !string.IsNullOrWhiteSpace(apiToken))
                Config.LiveMatchApiToken = apiToken;

            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BRICS_LIVE_STATE_SYNC_INTERVAL_SECONDS")) &&
                TryGetInt(root, "LiveMatchSyncIntervalSeconds", out var interval))
                Config.LiveMatchSyncIntervalSeconds = Math.Max(5, interval);

            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BRICS_LIVE_STATE_TIMEOUT_SECONDS")) &&
                TryGetInt(root, "LiveMatchTimeoutSeconds", out var timeout))
                Config.LiveMatchTimeoutSeconds = Math.Clamp(timeout, 1, 30);

            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BRICS_LIVE_STATE_MAX_RETRIES")) &&
                TryGetInt(root, "LiveMatchMaxRetries", out var retries))
                Config.LiveMatchMaxRetries = Math.Clamp(retries, 0, 10);

            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BRICS_LIVE_STATE_DEBUG")) &&
                TryGetBool(root, "LiveMatchDebug", out var debug))
                Config.LiveMatchDebug = debug;

            Console.WriteLine($"[BRICS] [LIVE STATE] Configuracao opcional carregada de {jsonPath}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[BRICS] [LIVE STATE] Aviso ao ler live-match.json ({ex.GetType().Name}); mantendo configuracao padrao.");
        }
    }

    private static bool TryGetBool(JsonElement root, string name, out bool value)
    {
        if (root.TryGetProperty(name, out var prop) && (prop.ValueKind == JsonValueKind.True || prop.ValueKind == JsonValueKind.False))
        {
            value = prop.GetBoolean();
            return true;
        }
        value = false;
        return false;
    }

    private static bool TryGetString(JsonElement root, string name, out string value)
    {
        if (root.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.String)
        {
            value = prop.GetString()?.Trim() ?? string.Empty;
            return true;
        }
        value = string.Empty;
        return false;
    }

    private static bool TryGetInt(JsonElement root, string name, out int value)
    {
        if (root.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.Number && prop.TryGetInt32(out value))
            return true;
        value = 0;
        return false;
    }

    private void OnLiveStatusCommand(CCSPlayerController? player, CommandInfo command)
    {
        if (player != null)
        {
            command.ReplyToCommand("[BRICS] [LIVE STATE] Comando permitido somente no console do servidor.");
            return;
        }

        command.ReplyToCommand(_liveMatchStateManager?.GetDiagnosticStatus()
            ?? "[BRICS] [LIVE STATE] Gerenciador nao inicializado.");
    }

    private void OnLiveSyncCommand(CCSPlayerController? player, CommandInfo command)
    {
        if (player != null)
        {
            command.ReplyToCommand("[BRICS] [LIVE STATE] Comando permitido somente no console do servidor.");
            return;
        }

        command.ReplyToCommand(_liveMatchStateManager?.RequestManualSync()
            ?? "[BRICS] [LIVE STATE] Gerenciador nao inicializado.");
    }

    private void OnRoomCloseStatusCommand(CCSPlayerController? player, CommandInfo command)
    {
        if (player != null)
        {
            command.ReplyToCommand("[Brics] Comando permitido somente no console do servidor.");
            return;
        }
        RoomClosePayload? payload = null;
        if (command.ArgCount != 1)
        {
            if (command.ArgCount != 3 || !long.TryParse(command.GetArg(1), out var matchId) ||
                !long.TryParse(command.GetArg(2), out var serverId) ||
                !RoomClosePayload.IsValidId(matchId) || !RoomClosePayload.IsValidId(serverId))
            {
                command.ReplyToCommand("Uso: css_roomclose_status [matchid servidor_id]");
                return;
            }
            payload = new RoomClosePayload(matchId, serverId);
        }
        Console.WriteLine($"[Brics] [RoomClose] DLL carregada: {ModulePath}; servidor configurado={_matchManager?.SelectedServerId ?? 0}");
        _ = Task.Run(async () =>
        {
            try
            {
                Console.WriteLine(_roomCloseManager == null ? "[Brics] [RoomClose] Emissor nao inicializado."
                    : await _roomCloseManager.GetStatusAsync(payload));
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Brics] [RoomClose] Falha no diagnostico: {ex.GetType().Name}");
            }
        });
    }

    private void OnRoomCloseRetryCommand(CCSPlayerController? player, CommandInfo command)
    {
        if (player != null)
        {
            command.ReplyToCommand("[Brics] Comando permitido somente no console do servidor.");
            return;
        }
        if (command.ArgCount != 3 || !long.TryParse(command.GetArg(1), out var matchId) ||
            !long.TryParse(command.GetArg(2), out var serverId) ||
            !RoomClosePayload.IsValidId(matchId) || !RoomClosePayload.IsValidId(serverId))
        {
            command.ReplyToCommand("Uso: css_roomclose_retry <matchid> <servidor_id>");
            return;
        }
        _ = ResumeRoomCloseAsync(new RoomClosePayload(matchId, serverId));
    }

    private async Task ResumeRoomCloseAsync(RoomClosePayload payload)
    {
        try
        {
            var resumed = _roomCloseManager != null && await _roomCloseManager.ResumeAsync(payload);
            Console.WriteLine($"[Brics] [RoomClose] matchid={payload.MatchId} servidor_id={payload.ServerId}: " +
                (resumed ? "Entrega retomada." : "Nenhuma entrega suspensa com esses IDs."));
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Brics] [RoomClose] Falha ao retomar entrega: {ex.GetType().Name}");
        }
    }

    public void StartDemoRecording(string? matchId = null, string? mapName = null)
    {
        var matchConfig = _matchManager?.GetCurrentMix()?.Configuration;
        if (string.IsNullOrWhiteSpace(matchId) && matchConfig != null)
        {
            _demoManager?.StartDemo(matchConfig);
            return;
        }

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

        if (_demoManager.IsStarting || _demoManager.IsRecording || _demoManager.IsFinalizing)
        {
            RespondToDemoCommand(player, commandInfo, $"Ja existe uma operacao de demo em andamento: {_demoManager.CurrentDemoName}");
            return;
        }

        var matchConfig = _matchManager?.GetCurrentMix()?.Configuration;
        if (commandInfo.ArgCount == 1 && matchConfig != null)
        {
            _demoManager.StartDemo(matchConfig);
        }
        else
        {
            var matchId = commandInfo.ArgCount > 1 ? commandInfo.GetArg(1) : matchConfig?.MatchId.ToString();
            var mapName = commandInfo.ArgCount > 2 ? commandInfo.GetArg(2) : _currentMapName;
            _demoManager.StartDemo(matchId, mapName);
        }

        RespondToDemoCommand(player, commandInfo, _demoManager.IsStarting
            ? $"Preparando gravacao: {_demoManager.CurrentDemoName}"
            : _demoManager.IsRecording
                ? $"Gravacao confirmada: {_demoManager.CurrentDemoName}"
            : "Nao foi possivel iniciar a gravacao. Verifique o console.");
    }

    private void OnDemoStopCommand(CCSPlayerController? player, CommandInfo commandInfo)
    {
        if (!CanUseAdminCommand(player))
        {
            RespondToDemoCommand(player, commandInfo, "Apenas administradores podem usar este comando!");
            return;
        }

        if (_demoManager == null || (!_demoManager.IsStarting && !_demoManager.IsRecording))
        {
            RespondToDemoCommand(player, commandInfo, "Nenhuma demo esta em gravacao.");
            return;
        }

        var demoName = _demoManager.CurrentDemoName;
        _demoManager.StopDemo("comando administrativo");
        RespondToDemoCommand(player, commandInfo, $"Gravacao parada: {demoName}");
    }

    private void OnDemoStatusCommand(CCSPlayerController? player, CommandInfo commandInfo)
    {
        if (!CanUseAdminCommand(player))
        {
            RespondToDemoCommand(player, commandInfo, "Apenas administradores podem usar este comando!");
            return;
        }

        if (_demoManager?.IsStarting == true)
            RespondToDemoCommand(player, commandInfo, $"Preparando: {_demoManager.CurrentDemoName}");
        else if (_demoManager?.IsRecording == true)
            RespondToDemoCommand(player, commandInfo, $"Gravando: {_demoManager.CurrentDemoName} | {_demoManager.CurrentDemoPath}");
        else if (_demoManager?.IsFinalizing == true)
            RespondToDemoCommand(player, commandInfo, $"Finalizando/upload: {_demoManager.CurrentDemoName}");
        else if (_demoManager?.IsUploading == true)
            RespondToDemoCommand(player, commandInfo, "Existe upload de demo em andamento.");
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

    private HookResult OnRoundMvp(EventRoundMvp @event, GameEventInfo info)
    {
        return _gameEventManager?.OnRoundMvp(@event) ?? HookResult.Continue;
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
        _matchManager?.StopMatchSearch();
        _knifeRoundManager?.CancelKnifeRound();
        _demoManager?.StopDemo("plugin descarregado");
        _gameEventManager?.Stop();
        _mvpMusicModule?.Dispose();
        if (_liveMatchStateManager != null)
            _ = _liveMatchStateManager.DisposeAsync();
        if (_roomCloseManager != null)
            _ = _roomCloseManager.DisposeAsync();
        Console.WriteLine("[Brics] Plugin descarregado com sucesso!");
    }
}
