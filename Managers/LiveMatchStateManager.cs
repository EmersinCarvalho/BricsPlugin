using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Brics.Models;
using Brics.Services;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Cvars;
using CounterStrikeSharp.API.Modules.Timers;
using CounterStrikeSharp.API.Modules.Utils;

namespace Brics.Managers;

public sealed record LivePlayerRuntimeInfo(
    string SteamId,
    string Name,
    CsTeam Team,
    bool Alive,
    bool Connected);

public sealed record LiveGameRulesInfo(
    int MaxRounds,
    int OvertimeMaxRounds,
    int? CtScore,
    int? TScore,
    bool IsHalftime,
    bool IsPaused);

/// <summary>
/// Isola leituras de entidades/convars do CounterStrikeSharp para que possam rodar
/// exclusivamente na thread principal do CS2 e ser substituidas por stubs em testes.
/// </summary>
public interface ILiveMatchGameStateProvider
{
    IReadOnlyList<LivePlayerRuntimeInfo> CapturePlayers();
    LiveGameRulesInfo CaptureGameRules(MatchApiResponse? config);
    void RunOnMainThread(Action action);
    IDisposable? ScheduleRepeating(float intervalSeconds, Action callback);
}

public sealed class Cs2LiveMatchGameStateProvider : ILiveMatchGameStateProvider
{
    private readonly BasePlugin _plugin;

    public Cs2LiveMatchGameStateProvider(BasePlugin plugin)
    {
        _plugin = plugin;
    }

    public IReadOnlyList<LivePlayerRuntimeInfo> CapturePlayers()
    {
        try
        {
            var players = Utilities.GetPlayers();
            if (players == null || players.Count == 0)
                return Array.Empty<LivePlayerRuntimeInfo>();

            var result = new List<LivePlayerRuntimeInfo>(players.Count);
            foreach (var player in players)
            {
                if (player == null || !player.IsValid || player.IsBot)
                    continue;

                var steamId = player.SteamID.ToString();
                if (string.IsNullOrWhiteSpace(steamId))
                    continue;

                result.Add(new LivePlayerRuntimeInfo(
                    SteamId: steamId,
                    Name: player.PlayerName ?? string.Empty,
                    Team: player.Team,
                    Alive: player.PawnIsAlive,
                    Connected: player.Connected == PlayerConnectedState.Connected));
            }

            return result;
        }
        catch
        {
            return Array.Empty<LivePlayerRuntimeInfo>();
        }
    }

    public LiveGameRulesInfo CaptureGameRules(MatchApiResponse? config)
    {
        var maxRounds = ReadConVarInt("mp_maxrounds") ?? ReadCvarInt(config, "mp_maxrounds") ?? 24;
        var overtimeMaxRounds = ReadConVarInt("mp_overtime_maxrounds") ?? ReadCvarInt(config, "mp_overtime_maxrounds") ?? 6;
        if (maxRounds < 2) maxRounds = 24;
        if (overtimeMaxRounds < 2) overtimeMaxRounds = 6;

        int? ctScore = null;
        int? tScore = null;
        var isPaused = false;

        try
        {
            var teams = Utilities.FindAllEntitiesByDesignerName<CCSTeam>("cs_team_manager");
            foreach (var team in teams)
            {
                if (team == null || !team.IsValid)
                    continue;

                if (team.TeamNum == (int)CsTeam.CounterTerrorist)
                    ctScore = team.Score;
                else if (team.TeamNum == (int)CsTeam.Terrorist)
                    tScore = team.Score;
            }
        }
        catch
        {
        }

        try
        {
            var proxy = Utilities.FindAllEntitiesByDesignerName<CCSGameRulesProxy>("cs_gamerules").FirstOrDefault();
            if (proxy?.GameRules != null)
                isPaused = proxy.GameRules.MatchWaitingForResume;
        }
        catch
        {
        }

        return new LiveGameRulesInfo(maxRounds, overtimeMaxRounds, ctScore, tScore, IsHalftime: false, IsPaused: isPaused);
    }

    public void RunOnMainThread(Action action) => Server.NextFrame(action);

    public IDisposable? ScheduleRepeating(float intervalSeconds, Action callback)
    {
        var timer = _plugin.AddTimer(intervalSeconds, callback, TimerFlags.REPEAT);
        return new TimerHandle(timer);
    }

    private static int? ReadConVarInt(string name)
    {
        try
        {
            var cvar = ConVar.Find(name);
            return cvar?.GetPrimitiveValue<int>();
        }
        catch
        {
            return null;
        }
    }

    private static int? ReadCvarInt(MatchApiResponse? config, string key)
    {
        if (config?.Cvars == null)
            return null;

        return config.Cvars.TryGetValue(key, out var raw) && int.TryParse(raw, out var value)
            ? value
            : null;
    }

    private sealed class TimerHandle(CounterStrikeSharp.API.Modules.Timers.Timer timer) : IDisposable
    {
        public void Dispose() => timer.Kill();
    }
}

public interface ILiveMatchStateManager : IAsyncDisposable
{
    bool IsEnabled { get; }
    void OnMatchLoaded(MixState mix, string? currentMap);
    void OnWarmupStarted(MixState? mix, string? currentMap);
    void OnMatchLiveStarted(MatchApiResponse config, long serverId, bool team1IsCT);
    void OnRoundStart();
    void QueueRoundEndUpdate();
    void QueuePauseStateChanged(bool isPaused);
    void QueueMatchFinished();
    void QueueMatchCancelled(string reason);
    void OnPlayerConnectionChanged();
    void OnMatchReset();
    string GetDiagnosticStatus();
    string RequestManualSync();
}

/// <summary>
/// Coordena a captura consistente do estado da partida e a entrega assincrona
/// para POST /sala/live-state sem bloquear a thread principal do CS2.
/// </summary>
public sealed class LiveMatchStateManager : ILiveMatchStateManager
{
    private const int DefaultQueueCapacity = 16;
    private const int MaxPlayerStatsCount = 24;
    private static readonly Regex SafeMapRegex = new(@"^[a-zA-Z0-9_.-]+$", RegexOptions.Compiled);
    private static readonly Regex DigitsRegex = new(@"^\d{5,32}$", RegexOptions.Compiled);
    private static readonly JsonSerializerOptions CheckpointJsonOptions = new() { WriteIndented = false };

    private sealed record QueuedItem(
        LiveMatchStatePayload Payload,
        string Fingerprint,
        bool IsTerminal,
        bool ForceSend,
        long MatchGeneration,
        LiveSequenceCheckpoint Checkpoint);

    private sealed record LiveSequenceCheckpoint(
        string MatchId,
        long ServerId,
        long LastSequence,
        string LastStatus,
        DateTime LastUpdatedAtUtc);

    private sealed class MatchContext
    {
        public long RoomId { get; init; }
        public long ServerId { get; init; }
        public string MatchId { get; init; } = string.Empty;
        public string? Map { get; set; }
        public MatchApiResponse Config { get; set; } = new();
        public string Team1Name { get; set; } = string.Empty;
        public string Team2Name { get; set; } = string.Empty;
        public bool Team1IsCtStart { get; set; } = true;
        public bool LastKnownTeam1IsCt { get; set; } = true;
        public bool HasSideAssignment { get; set; }
        public bool HasLiveStarted { get; set; }
        public string CurrentStatus { get; set; } = "waiting";
        public string StatusBeforePause { get; set; } = "live";
        public bool IsPaused { get; set; }
        public bool IsFinished { get; set; }
        public bool IsCancelled { get; set; }
        public long Sequence { get; set; }
        public DateTime LastUpdatedAtUtc { get; set; } = DateTime.MinValue;
        public int LastRound { get; set; }
        public int? LastScoreA { get; set; }
        public int? LastScoreB { get; set; }
        public bool ScoreSynced { get; set; }
        public string? LastDeliveredFingerprint { get; set; }
        public bool LastDeliverySucceeded { get; set; }
        public bool NeedsRecoverySync { get; set; }
        public bool DirtyForPeriodicSync { get; set; }
        public long Generation { get; init; }
    }

    private readonly LiveMatchConfigOptions _options;
    private readonly ILiveMatchApiClient? _apiClient;
    private readonly IRankStatsManager? _rankStatsManager;
    private readonly ILiveMatchGameStateProvider _gameStateProvider;
    private readonly string _stateDirectory;
    private readonly int _queueCapacity;
    private readonly Func<int, TimeSpan> _retryDelayProvider;

    private readonly object _stateLock = new();
    private readonly object _queueLock = new();
    private readonly List<QueuedItem> _queue = new();
    private readonly SemaphoreSlim _signal = new(0);
    private readonly CancellationTokenSource _stop = new();
    private readonly Task? _worker;

    private MatchContext? _context;
    private long _generationCounter;
    private IDisposable? _periodicTimer;
    private bool _acceptingEvents = true;
    private bool _disposed;

    // Diagnostico thread-safe (sem expor tokens).
    private string _lastHttpResult = "-";
    private DateTime? _lastSyncUtc;
    private DateTime _lastErrorLogUtc = DateTime.MinValue;
    private int _droppedIntermediateCount;

    public bool IsEnabled => _options.Enabled && _apiClient != null;

    public LiveMatchStateManager(
        LiveMatchConfigOptions options,
        ILiveMatchApiClient? apiClient,
        IRankStatsManager? rankStatsManager,
        ILiveMatchGameStateProvider gameStateProvider,
        string stateDirectory,
        int queueCapacity = DefaultQueueCapacity,
        Func<int, TimeSpan>? retryDelayProvider = null,
        bool startPeriodicTimerAutomatically = true)
    {
        _options = options;
        _apiClient = options.Enabled ? apiClient : null;
        _rankStatsManager = rankStatsManager;
        _gameStateProvider = gameStateProvider;
        _stateDirectory = stateDirectory;
        _queueCapacity = Math.Max(2, queueCapacity);
        _retryDelayProvider = retryDelayProvider ?? DefaultRetryDelay;
        _startPeriodicTimerAutomatically = startPeriodicTimerAutomatically;

        if (!IsEnabled)
        {
            Console.WriteLine("[BRICS] [LIVE STATE] Sincronizacao ao vivo desativada.");
            return;
        }

        if (_apiClient?.ConfigurationError != null)
        {
            Console.WriteLine($"[BRICS] [LIVE STATE] Sincronizacao pausada: {_apiClient.ConfigurationError}. Verifique URL/token.");
        }
        else
        {
            Console.WriteLine("[BRICS] [LIVE STATE] Sincronizacao inicializada.");
        }

        _worker = Task.Run(() => ProcessQueueAsync(_stop.Token));
    }

    private readonly bool _startPeriodicTimerAutomatically;

    public void OnMatchLoaded(MixState mix, string? currentMap)
    {
        if (!IsEnabled || !_acceptingEvents || mix.Configuration == null)
            return;

        if (!RoomClosePayload.IsValidId(mix.MatchId) || !RoomClosePayload.IsValidId(mix.ServerId))
            return;

        var config = mix.Configuration;
        var map = NormalizeMap(currentMap) ?? NormalizeMap(config.MapList.FirstOrDefault());

        MatchContext ctx;
        bool isNewAssociation;
        lock (_stateLock)
        {
            if (_context != null &&
                _context.RoomId == mix.MatchId &&
                _context.ServerId == mix.ServerId &&
                !_context.IsCancelled)
            {
                _context.Config = config;
                if (!string.IsNullOrWhiteSpace(map))
                    _context.Map = map;
                if (_context.IsFinished)
                    return;
                ctx = _context;
                isNewAssociation = false;
            }
            else
            {
                ctx = CreateContext(mix.MatchId, mix.ServerId, config, map);
                _context = ctx;
                isNewAssociation = true;
            }
        }

        if (isNewAssociation)
        {
            Console.WriteLine($"[BRICS] [LIVE STATE] Sala {ctx.RoomId} associada ao servidor {ctx.ServerId}.");
            EnsurePeriodicTimer();
        }

        // Enquanto ainda nao entrou no live, publica estado "waiting" apenas se mapa ja estiver definido.
        if (!ctx.HasLiveStarted && !ctx.IsFinished && !ctx.IsCancelled && !string.IsNullOrWhiteSpace(ctx.Map))
        {
            EnqueueFromSnapshot(ctx, statusOverride: "waiting", roundOverride: 0, forceScoreZero: true,
                winnerTeam: null, mvp: null, isTerminal: false, forceSend: false, includeRuntimePlayers: true);
        }
    }

    public void OnWarmupStarted(MixState? mix, string? currentMap)
    {
        if (!IsEnabled || !_acceptingEvents || mix?.Configuration == null)
            return;

        if (!RoomClosePayload.IsValidId(mix.MatchId) || !RoomClosePayload.IsValidId(mix.ServerId))
            return;

        MatchContext ctx;
        lock (_stateLock)
        {
            if (_context == null || _context.RoomId != mix.MatchId || _context.ServerId != mix.ServerId || _context.IsCancelled)
            {
                ctx = CreateContext(mix.MatchId, mix.ServerId, mix.Configuration,
                    NormalizeMap(currentMap) ?? NormalizeMap(mix.Configuration.MapList.FirstOrDefault()));
                _context = ctx;
                Console.WriteLine($"[BRICS] [LIVE STATE] Sala {ctx.RoomId} associada ao servidor {ctx.ServerId}.");
            }
            else
            {
                ctx = _context;
                var map = NormalizeMap(currentMap) ?? NormalizeMap(mix.Configuration.MapList.FirstOrDefault());
                if (!string.IsNullOrWhiteSpace(map))
                    ctx.Map = map;
            }

            if (ctx.IsFinished || ctx.IsCancelled || ctx.HasLiveStarted)
                return;

            ctx.CurrentStatus = "warmup";
        }

        EnsurePeriodicTimer();
        EnqueueFromSnapshot(ctx, statusOverride: "warmup", roundOverride: 0, forceScoreZero: true,
            winnerTeam: null, mvp: null, isTerminal: false, forceSend: false, includeRuntimePlayers: true);
    }

    public void OnMatchLiveStarted(MatchApiResponse config, long serverId, bool team1IsCT)
    {
        if (!IsEnabled || !_acceptingEvents)
            return;

        if (!RoomClosePayload.IsValidId(config.MatchId) || !RoomClosePayload.IsValidId(serverId))
            return;

        MatchContext ctx;
        lock (_stateLock)
        {
            if (_context == null || _context.RoomId != config.MatchId || _context.ServerId != serverId || _context.IsCancelled)
            {
                ctx = CreateContext(config.MatchId, serverId, config, NormalizeMap(config.MapList.FirstOrDefault()));
                _context = ctx;
            }
            else
            {
                ctx = _context;
                ctx.Config = config;
                ctx.Team1Name = config.Team1.Name;
                ctx.Team2Name = config.Team2.Name;
                var map = NormalizeMap(config.MapList.FirstOrDefault());
                if (!string.IsNullOrWhiteSpace(map))
                    ctx.Map = map;
            }

            if (ctx.IsFinished)
            {
                DebugLog("Partida ja finalizada anteriormente; ignorando inicio live para evitar regressao.");
                return;
            }

            ctx.Team1IsCtStart = team1IsCT;
            ctx.LastKnownTeam1IsCt = team1IsCT;
            ctx.HasSideAssignment = true;
            ctx.HasLiveStarted = true;
            ctx.IsPaused = false;
            ctx.CurrentStatus = "live";
            ctx.StatusBeforePause = "live";
            ctx.LastScoreA = 0;
            ctx.LastScoreB = 0;
            ctx.LastRound = 1;
            ctx.ScoreSynced = true;
        }

        EnsurePeriodicTimer();
        Console.WriteLine($"[BRICS] [LIVE STATE] Partida iniciada (sala {ctx.RoomId}, servidor {ctx.ServerId}).");

        EnqueueFromSnapshot(ctx, statusOverride: "live", roundOverride: 1, forceScoreZero: true,
            winnerTeam: null, mvp: null, isTerminal: false, forceSend: true, includeRuntimePlayers: true);
    }

    public void OnRoundStart()
    {
        if (!IsEnabled || !_acceptingEvents)
            return;

        MatchContext? ctx;
        long generation;
        lock (_stateLock)
        {
            ctx = _context;
            if (ctx == null || !ctx.HasLiveStarted || ctx.IsFinished || ctx.IsCancelled)
                return;
            generation = ctx.Generation;
        }

        _gameStateProvider.RunOnMainThread(() => CaptureAndEnqueueRoundStart(ctx, generation));
    }

    public void QueueRoundEndUpdate()
    {
        if (!IsEnabled || !_acceptingEvents)
            return;

        MatchContext? ctx;
        long generation;
        lock (_stateLock)
        {
            ctx = _context;
            if (ctx == null || !ctx.HasLiveStarted || ctx.IsFinished || ctx.IsCancelled)
                return;
            generation = ctx.Generation;
        }

        _gameStateProvider.RunOnMainThread(() => CaptureAndEnqueueRoundEnd(ctx, generation));
    }

    public void QueuePauseStateChanged(bool isPaused)
    {
        if (!IsEnabled || !_acceptingEvents)
            return;

        MatchContext? ctx;
        string targetStatus;
        lock (_stateLock)
        {
            ctx = _context;
            if (ctx == null || ctx.IsFinished || ctx.IsCancelled || !ctx.HasLiveStarted)
                return;

            if (isPaused)
            {
                if (!ctx.IsPaused)
                    ctx.StatusBeforePause = ctx.CurrentStatus == "paused" ? "live" : ctx.CurrentStatus;
                ctx.IsPaused = true;
                ctx.CurrentStatus = "paused";
                targetStatus = "paused";
            }
            else
            {
                ctx.IsPaused = false;
                targetStatus = ctx.StatusBeforePause is "live" or "overtime" or "halftime"
                    ? ctx.StatusBeforePause
                    : "live";
                ctx.CurrentStatus = targetStatus;
            }
        }

        EnqueueFromSnapshot(ctx, statusOverride: targetStatus, roundOverride: null, forceScoreZero: false,
            winnerTeam: null, mvp: null, isTerminal: false, forceSend: true, includeRuntimePlayers: true);
    }

    /// <summary>
    /// Captura sincronamente o snapshot final ANTES de RankStatsManager.FinishAndSendAsync()
    /// limpar o estado das estatisticas.
    /// </summary>
    public void QueueMatchFinished()
    {
        if (!IsEnabled || !_acceptingEvents)
            return;

        MatchContext? ctx;
        lock (_stateLock)
        {
            ctx = _context;
            if (ctx == null || ctx.IsFinished)
                return;
            ctx.IsFinished = true;
            ctx.IsCancelled = false;
            ctx.IsPaused = false;
            ctx.CurrentStatus = "finished";
        }

        StopPeriodicTimer();

        var snapshot = _rankStatsManager?.GetCurrentSnapshot();
        var runtimePlayers = _gameStateProvider.CapturePlayers();
        var rules = _gameStateProvider.CaptureGameRules(ctx.Config);

        int? scoreA = snapshot != null ? snapshot.Team1Rounds : ctx.LastScoreA;
        int? scoreB = snapshot != null ? snapshot.Team2Rounds : ctx.LastScoreB;
        string? winnerTeam = null;
        if (scoreA.HasValue && scoreB.HasValue)
        {
            winnerTeam = scoreA.Value > scoreB.Value ? "teamA"
                : scoreB.Value > scoreA.Value ? "teamB"
                : "draw";
        }

        var mvp = ResolveMvp(snapshot);
        EnqueueInternal(ctx, "finished", snapshot?.RoundsPlayed ?? ctx.LastRound,
            scoreA, scoreB, winnerTeam, mvp, snapshot, runtimePlayers, rules,
            isTerminal: true, forceSend: true);

        Console.WriteLine($"[BRICS] [LIVE STATE] Estado final enfileirado (sala {ctx.RoomId}: {scoreA?.ToString() ?? "?"} x {scoreB?.ToString() ?? "?"}).");
    }

    public void QueueMatchCancelled(string reason)
    {
        if (!IsEnabled || !_acceptingEvents)
            return;

        MatchContext? ctx;
        lock (_stateLock)
        {
            ctx = _context;
            if (ctx == null || ctx.IsFinished || ctx.IsCancelled)
                return;
            ctx.IsCancelled = true;
            ctx.IsPaused = false;
            ctx.CurrentStatus = "cancelled";
        }

        StopPeriodicTimer();

        var snapshot = _rankStatsManager?.GetCurrentSnapshot();
        var runtimePlayers = _gameStateProvider.CapturePlayers();
        var rules = _gameStateProvider.CaptureGameRules(ctx.Config);
        int? scoreA = snapshot != null ? snapshot.Team1Rounds : ctx.LastScoreA;
        int? scoreB = snapshot != null ? snapshot.Team2Rounds : ctx.LastScoreB;

        EnqueueInternal(ctx, "cancelled", snapshot?.RoundsPlayed ?? ctx.LastRound,
            scoreA, scoreB, winnerTeam: null, mvp: null, snapshot, runtimePlayers, rules,
            isTerminal: true, forceSend: true);

        Console.WriteLine($"[BRICS] [LIVE STATE] Partida {ctx.RoomId} cancelada ({reason}).");
    }

    public void OnPlayerConnectionChanged()
    {
        if (!IsEnabled || !_acceptingEvents)
            return;

        lock (_stateLock)
        {
            if (_context != null && !_context.IsFinished && !_context.IsCancelled)
                _context.DirtyForPeriodicSync = true;
        }
    }

    public void OnMatchReset()
    {
        StopPeriodicTimer();
        lock (_stateLock)
        {
            // Nao limpa a fila de envio: um snapshot final/cancelado ainda pendente
            // sera entregue pelo worker em background.
            _context = null;
        }
    }

    public string GetDiagnosticStatus()
    {
        int pendingCount;
        lock (_queueLock)
        {
            pendingCount = _queue.Count;
        }

        MatchContext? ctx;
        lock (_stateLock)
        {
            ctx = _context;
        }

        var enabledText = IsEnabled ? "ATIVO" : "DESATIVADO";
        var configText = _apiClient?.ConfigurationError ?? "OK";
        var lastSyncText = _lastSyncUtc?.ToString("O") ?? "-";
        var scoreText = ctx != null && ctx.LastScoreA.HasValue && ctx.LastScoreB.HasValue
            ? $"{ctx.LastScoreA} x {ctx.LastScoreB}"
            : "-";

        return $"[BRICS] [LIVE STATE] estado={enabledText} config={configText} " +
               $"sala={ctx?.RoomId.ToString() ?? "-"} servidor={ctx?.ServerId.ToString() ?? "-"} " +
               $"partida={ctx?.MatchId ?? "-"} fase={ctx?.CurrentStatus ?? "-"} " +
               $"mapa={ctx?.Map ?? "-"} placar={scoreText} round={ctx?.LastRound ?? 0} " +
               $"seq={ctx?.Sequence ?? 0} ultima_sync={lastSyncText} " +
               $"ultimo_http={_lastHttpResult} pendentes={pendingCount} " +
               $"consolidados={Volatile.Read(ref _droppedIntermediateCount)}";
    }

    public string RequestManualSync()
    {
        if (!IsEnabled)
            return "[BRICS] [LIVE STATE] Sincronizacao ao vivo esta desativada.";

        MatchContext? ctx;
        long generation;
        lock (_stateLock)
        {
            ctx = _context;
            if (ctx == null || ctx.IsFinished || ctx.IsCancelled)
                return "[BRICS] [LIVE STATE] Nenhuma partida ativa para sincronizar.";
            generation = ctx.Generation;
        }

        _gameStateProvider.RunOnMainThread(() =>
        {
            lock (_stateLock)
            {
                if (_context == null || _context.Generation != generation || _context.IsFinished || _context.IsCancelled)
                    return;
            }

            EnqueueFromSnapshot(ctx, statusOverride: null, roundOverride: null,
                forceScoreZero: !ctx.HasLiveStarted, winnerTeam: null, mvp: null,
                isTerminal: false, forceSend: true, includeRuntimePlayers: true);
        });

        return $"[BRICS] [LIVE STATE] Sincronizacao manual solicitada para sala {ctx.RoomId}.";
    }

    /// <summary>
    /// Permite disparar explicitamente um ciclo de recuperacao periodica em testes ou diagnosticos.
    /// </summary>
    public void TriggerPeriodicSyncTick()
    {
        if (!IsEnabled || !_acceptingEvents)
            return;

        MatchContext? ctx;
        long generation;
        lock (_stateLock)
        {
            ctx = _context;
            if (ctx == null || ctx.IsFinished || ctx.IsCancelled)
                return;
            generation = ctx.Generation;
        }

        _gameStateProvider.RunOnMainThread(() =>
        {
            bool forceSend;
            lock (_stateLock)
            {
                if (_context == null || _context.Generation != generation || _context.IsFinished || _context.IsCancelled)
                    return;
                forceSend = _context.NeedsRecoverySync;
                if (!forceSend && !_context.DirtyForPeriodicSync && !_context.HasLiveStarted)
                    return;
                _context.DirtyForPeriodicSync = false;
            }

            EnqueueFromSnapshot(ctx, statusOverride: null, roundOverride: null,
                forceScoreZero: !ctx.HasLiveStarted, winnerTeam: null, mvp: null,
                isTerminal: false, forceSend: forceSend, includeRuntimePlayers: true);
        });
    }

    private void CaptureAndEnqueueRoundStart(MatchContext ctx, long generation)
    {
        var snapshot = _rankStatsManager?.GetCurrentSnapshot();
        var runtimePlayers = _gameStateProvider.CapturePlayers();
        var rules = _gameStateProvider.CaptureGameRules(ctx.Config);

        // Deteta restauro de round se os placares oficiais do CS2 forem menores que os contabilizados.
        if (snapshot != null && rules.CtScore.HasValue && rules.TScore.HasValue)
        {
            var gameTotal = rules.CtScore.Value + rules.TScore.Value;
            if (gameTotal > 0 && gameTotal < snapshot.RoundsPlayed)
            {
                var team1IsCtForRestore = ResolveSide(ctx, snapshot, runtimePlayers, rules);
                var team1Score = team1IsCtForRestore ? rules.CtScore.Value : rules.TScore.Value;
                var team2Score = team1IsCtForRestore ? rules.TScore.Value : rules.CtScore.Value;
                if (_rankStatsManager?.TryReconcileRoundRestore(team1Score, team2Score) == true)
                {
                    Console.WriteLine($"[BRICS] [LIVE STATE] Restauro de round detetado: {team1Score} x {team2Score}.");
                    snapshot = _rankStatsManager.GetCurrentSnapshot();
                }
            }
        }

        bool swapped;
        string status;
        int round;
        lock (_stateLock)
        {
            if (_context == null || _context.Generation != generation || _context.IsFinished || _context.IsCancelled)
                return;

            var team1IsCt = ResolveSide(ctx, snapshot, runtimePlayers, rules);
            swapped = ctx.HasSideAssignment && ctx.LastKnownTeam1IsCt != team1IsCt;
            ctx.LastKnownTeam1IsCt = team1IsCt;
            ctx.HasSideAssignment = true;

            var roundsPlayed = snapshot?.RoundsPlayed ?? Math.Max(0, ctx.LastRound - 1);
            round = roundsPlayed + 1;

            var phaseStatus = roundsPlayed >= rules.MaxRounds ? "overtime" : "live";
            if (ctx.IsPaused)
            {
                ctx.StatusBeforePause = phaseStatus;
                status = "paused";
            }
            else
            {
                status = phaseStatus;
                ctx.CurrentStatus = status;
            }
        }

        if (swapped)
            Console.WriteLine("[BRICS] [LIVE STATE] Troca de lados detetada.");

        EnqueueInternal(ctx, status, round,
            snapshot?.Team1Rounds ?? ctx.LastScoreA ?? 0,
            snapshot?.Team2Rounds ?? ctx.LastScoreB ?? 0,
            winnerTeam: null, mvp: null, snapshot, runtimePlayers, rules,
            isTerminal: false, forceSend: swapped);
    }

    private void CaptureAndEnqueueRoundEnd(MatchContext ctx, long generation)
    {
        var snapshot = _rankStatsManager?.GetCurrentSnapshot();
        var runtimePlayers = _gameStateProvider.CapturePlayers();
        var rules = _gameStateProvider.CaptureGameRules(ctx.Config);

        bool swapped;
        string status;
        int round;
        int? scoreA;
        int? scoreB;
        lock (_stateLock)
        {
            if (_context == null || _context.Generation != generation || _context.IsFinished || _context.IsCancelled)
                return;

            var team1IsCt = ResolveSide(ctx, snapshot, runtimePlayers, rules);
            swapped = ctx.HasSideAssignment && ctx.LastKnownTeam1IsCt != team1IsCt;
            ctx.LastKnownTeam1IsCt = team1IsCt;
            ctx.HasSideAssignment = true;

            if (snapshot != null)
            {
                scoreA = snapshot.Team1Rounds;
                scoreB = snapshot.Team2Rounds;
                round = snapshot.RoundsPlayed;
            }
            else
            {
                scoreA = ctx.LastScoreA;
                scoreB = ctx.LastScoreB;
                round = ctx.LastRound;
            }

            var halfRounds = Math.Max(1, rules.MaxRounds / 2);
            var phaseStatus = ResolvePhaseAfterRoundEnd(round, halfRounds, rules.MaxRounds, rules.IsHalftime);
            if (ctx.IsPaused)
            {
                ctx.StatusBeforePause = phaseStatus;
                status = "paused";
            }
            else
            {
                status = phaseStatus;
                ctx.CurrentStatus = status;
            }
        }

        if (swapped)
            Console.WriteLine("[BRICS] [LIVE STATE] Troca de lados detetada.");

        if (scoreA.HasValue && scoreB.HasValue)
            Console.WriteLine($"[BRICS] [LIVE STATE] Round {round} | {ctx.Team1Name} {scoreA} x {scoreB} {ctx.Team2Name}.");

        EnqueueInternal(ctx, status, round, scoreA, scoreB,
            winnerTeam: null, mvp: null, snapshot, runtimePlayers, rules,
            isTerminal: false, forceSend: true);
    }

    private void EnqueueFromSnapshot(
        MatchContext ctx,
        string? statusOverride,
        int? roundOverride,
        bool forceScoreZero,
        string? winnerTeam,
        LiveMatchMvpPayload? mvp,
        bool isTerminal,
        bool forceSend,
        bool includeRuntimePlayers)
    {
        var snapshot = _rankStatsManager?.GetCurrentSnapshot();
        var runtimePlayers = includeRuntimePlayers ? _gameStateProvider.CapturePlayers() : Array.Empty<LivePlayerRuntimeInfo>();
        var rules = _gameStateProvider.CaptureGameRules(ctx.Config);

        int? scoreA;
        int? scoreB;
        int round;
        string status;

        lock (_stateLock)
        {
            if (ctx.IsCancelled && !isTerminal)
                return;

            status = statusOverride ?? ctx.CurrentStatus;
            if (forceScoreZero && snapshot == null)
            {
                scoreA = 0;
                scoreB = 0;
                round = roundOverride ?? 0;
            }
            else if (snapshot != null)
            {
                scoreA = snapshot.Team1Rounds;
                scoreB = snapshot.Team2Rounds;
                round = roundOverride ?? snapshot.RoundsPlayed;
            }
            else
            {
                scoreA = ctx.LastScoreA;
                scoreB = ctx.LastScoreB;
                round = roundOverride ?? ctx.LastRound;
            }
        }

        EnqueueInternal(ctx, status, round, scoreA, scoreB, winnerTeam, mvp,
            snapshot, runtimePlayers, rules, isTerminal, forceSend);
    }

    private void EnqueueInternal(
        MatchContext ctx,
        string status,
        int round,
        int? scoreA,
        int? scoreB,
        string? winnerTeam,
        LiveMatchMvpPayload? mvp,
        RankMatchSnapshot? snapshot,
        IReadOnlyList<LivePlayerRuntimeInfo> runtimePlayers,
        LiveGameRulesInfo rules,
        bool isTerminal,
        bool forceSend)
    {
        LiveMatchStatePayload payload;
        string fingerprint;
        LiveSequenceCheckpoint checkpoint;

        lock (_stateLock)
        {
            var team1IsCt = ctx.HasSideAssignment
                ? ResolveSide(ctx, snapshot, runtimePlayers, rules)
                : ctx.Team1IsCtStart;
            ctx.LastKnownTeam1IsCt = team1IsCt;

            var sideA = ctx.HasSideAssignment ? (team1IsCt ? "CT" : "TR") : null;
            var sideB = ctx.HasSideAssignment ? (team1IsCt ? "TR" : "CT") : null;

            var hasScores = scoreA.HasValue && scoreB.HasValue;
            ctx.LastRound = round;
            ctx.LastScoreA = scoreA;
            ctx.LastScoreB = scoreB;
            ctx.ScoreSynced = hasScores;

            var sequence = ++ctx.Sequence;
            var nowUtc = DateTime.UtcNow;
            var updatedAtUtc = nowUtc > ctx.LastUpdatedAtUtc ? nowUtc : ctx.LastUpdatedAtUtc.AddMilliseconds(1);
            ctx.LastUpdatedAtUtc = updatedAtUtc;

            var players = BuildPlayerStats(ctx.Config, snapshot, runtimePlayers);
            var series = ctx.Config.NumMaps > 1 && ctx.Config.NumMaps <= 9
                ? new LiveMatchSeriesPayload { MapNumber = 1, BestOf = ctx.Config.NumMaps }
                : null;

            payload = new LiveMatchStatePayload
            {
                RoomId = ctx.RoomId,
                ServerId = ctx.ServerId,
                MatchId = ctx.MatchId,
                Map = NormalizeMap(ctx.Map) ?? NormalizeMap(snapshot?.Map),
                Status = status,
                Round = Math.Max(0, round),
                ScoreSynced = hasScores,
                TeamA = new LiveMatchTeamPayload
                {
                    Id = "team-1",
                    Name = Truncate(ctx.Team1Name, 150),
                    Score = scoreA,
                    Side = sideA
                },
                TeamB = new LiveMatchTeamPayload
                {
                    Id = "team-2",
                    Name = Truncate(ctx.Team2Name, 150),
                    Score = scoreB,
                    Side = sideB
                },
                Series = series,
                WinnerTeam = winnerTeam,
                Mvp = mvp,
                PlayerStats = players.Count > 0 ? players : null,
                Sequence = sequence,
                UpdatedAt = updatedAtUtc.ToString("O")
            };

            fingerprint = ComputeFingerprint(payload);
            checkpoint = new LiveSequenceCheckpoint(ctx.MatchId, ctx.ServerId, sequence, status, updatedAtUtc);
        }

        var item = new QueuedItem(payload, fingerprint, isTerminal, forceSend, ctx.Generation, checkpoint);
        lock (_queueLock)
        {
            if (!_acceptingEvents && !isTerminal)
                return;

            // Consolida snapshots intermediarios pendentes da mesma partida preservando sempre o mais recente.
            if (!isTerminal)
            {
                var replaced = false;
                for (var i = _queue.Count - 1; i >= 0; i--)
                {
                    if (!_queue[i].IsTerminal &&
                        _queue[i].Payload.MatchId == payload.MatchId &&
                        _queue[i].Payload.ServerId == payload.ServerId)
                    {
                        _queue[i] = item;
                        Interlocked.Increment(ref _droppedIntermediateCount);
                        replaced = true;
                        break;
                    }
                }

                if (replaced)
                    return;
            }
            else
            {
                // Estado terminal remove snapshots intermediarios pendentes da mesma partida.
                for (var i = _queue.Count - 1; i >= 0; i--)
                {
                    if (!_queue[i].IsTerminal &&
                        _queue[i].Payload.MatchId == payload.MatchId &&
                        _queue[i].Payload.ServerId == payload.ServerId)
                    {
                        _queue.RemoveAt(i);
                        Interlocked.Increment(ref _droppedIntermediateCount);
                    }
                }
            }

            // Respeita limite da fila sem jamais descartar um estado terminal.
            while (_queue.Count >= _queueCapacity)
            {
                var evictIndex = _queue.FindIndex(existing => !existing.IsTerminal);
                if (evictIndex < 0)
                    break;
                _queue.RemoveAt(evictIndex);
                Interlocked.Increment(ref _droppedIntermediateCount);
            }

            _queue.Add(item);
            _signal.Release();
        }
    }

    private async Task ProcessQueueAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (true)
            {
                QueuedItem? item = null;
                lock (_queueLock)
                {
                    if (_queue.Count > 0)
                    {
                        item = _queue[0];
                        _queue.RemoveAt(0);
                    }
                }

                if (item == null)
                {
                    if (cancellationToken.IsCancellationRequested)
                        break;
                    await _signal.WaitAsync(cancellationToken).ConfigureAwait(false);
                    continue;
                }

                // Evita reenvio redundante quando o mesmo conteudo ja foi confirmado.
                if (!item.IsTerminal && !item.ForceSend)
                {
                    lock (_stateLock)
                    {
                        if (_context != null &&
                            _context.Generation == item.MatchGeneration &&
                            _context.LastDeliverySucceeded &&
                            _context.LastDeliveredFingerprint == item.Fingerprint)
                        {
                            continue;
                        }
                    }
                }

                await DeliverWithRetryAsync(item, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[BRICS] [LIVE STATE] Worker interrompido: {ex.GetType().Name}");
        }
    }

    private async Task DeliverWithRetryAsync(QueuedItem item, CancellationToken cancellationToken)
    {
        if (_apiClient == null)
            return;

        var maxAttempts = Math.Max(1, _options.MaxRetries + 1);
        LiveMatchDeliveryResult lastResult = new(false, false, false, true, null, "NOT_SENT");

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            lastResult = await _apiClient.SendAsync(item.Payload, cancellationToken).ConfigureAwait(false);
            _lastHttpResult = lastResult.HttpStatus.HasValue
                ? $"{lastResult.HttpStatus}:{lastResult.Code}"
                : lastResult.Code;

            if (lastResult.Succeeded)
            {
                _lastSyncUtc = DateTime.UtcNow;
                lock (_stateLock)
                {
                    if (_context != null && _context.Generation == item.MatchGeneration)
                    {
                        _context.LastDeliveredFingerprint = item.Fingerprint;
                        _context.LastDeliverySucceeded = true;
                        _context.NeedsRecoverySync = false;
                    }
                }

                PersistCheckpointSafe(item.Checkpoint);

                if (item.IsTerminal && item.Payload.Status == "finished")
                    Console.WriteLine("[BRICS] [LIVE STATE] Estado final enviado.");
                else if (_options.Debug)
                    Console.WriteLine($"[BRICS] [LIVE STATE] seq={item.Payload.Sequence} status={item.Payload.Status} round={item.Payload.Round} resultado={_lastHttpResult}");

                return;
            }

            if (lastResult.PermanentFailure)
            {
                LogThrottledError($"Falha nao recuperavel ao enviar estado ({_lastHttpResult}).");
                if (item.IsTerminal && item.Payload.Status == "finished")
                    _apiClient.SaveFinalFallback(item.Payload, lastResult.Code);
                PersistCheckpointSafe(item.Checkpoint);
                return;
            }

            if (attempt < maxAttempts)
            {
                var delay = lastResult.RetryAfter ?? _retryDelayProvider(attempt);
                LogThrottledError($"API indisponivel ({_lastHttpResult}). Nova tentativa agendada.");
                await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
            }
        }

        // Esgotou tentativas transitorias: marca para recuperacao periodica e preserva resultado final em disco.
        lock (_stateLock)
        {
            if (_context != null && _context.Generation == item.MatchGeneration)
            {
                _context.LastDeliverySucceeded = false;
                _context.NeedsRecoverySync = true;
            }
        }

        PersistCheckpointSafe(item.Checkpoint);
        if (item.IsTerminal && item.Payload.Status == "finished")
            _apiClient.SaveFinalFallback(item.Payload, lastResult.Code);
        else
            LogThrottledError($"API indisponivel apos {maxAttempts} tentativas ({_lastHttpResult}). Recuperacao periodica ativa.");
    }

    private MatchContext CreateContext(long roomId, long serverId, MatchApiResponse config, string? map)
    {
        var matchId = roomId.ToString();
        var checkpoint = LoadCheckpointSafe(serverId, matchId);
        var isFinished = string.Equals(checkpoint?.LastStatus, "finished", StringComparison.OrdinalIgnoreCase);

        return new MatchContext
        {
            RoomId = roomId,
            ServerId = serverId,
            MatchId = matchId,
            Map = map,
            Config = config,
            Team1Name = config.Team1.Name,
            Team2Name = config.Team2.Name,
            Sequence = checkpoint?.LastSequence ?? 0,
            LastUpdatedAtUtc = checkpoint?.LastUpdatedAtUtc ?? DateTime.MinValue,
            IsFinished = isFinished,
            CurrentStatus = isFinished ? "finished" : "waiting",
            Generation = Interlocked.Increment(ref _generationCounter)
        };
    }

    private static bool ResolveSide(
        MatchContext ctx,
        RankMatchSnapshot? snapshot,
        IReadOnlyList<LivePlayerRuntimeInfo> runtimePlayers,
        LiveGameRulesInfo rules)
    {
        var active = runtimePlayers
            .Select(p => (p.SteamId, p.Team))
            .ToList();

        return RankStatsManager.ResolveTeam1IsCurrentlyCt(
            ctx.Config,
            snapshot?.Team1IsCtStart ?? ctx.Team1IsCtStart,
            snapshot?.RoundsPlayed ?? 0,
            rules.MaxRounds,
            rules.OvertimeMaxRounds,
            active);
    }

    private static string ResolvePhaseAfterRoundEnd(int roundsPlayed, int halfRounds, int maxRounds, bool isHalftime)
    {
        if (isHalftime || roundsPlayed == halfRounds)
            return "halftime";
        if (roundsPlayed >= maxRounds)
            return "overtime";
        return "live";
    }

    private static List<LiveMatchPlayerPayload> BuildPlayerStats(
        MatchApiResponse config,
        RankMatchSnapshot? snapshot,
        IReadOnlyList<LivePlayerRuntimeInfo> runtimePlayers)
    {
        var runtimeById = new Dictionary<string, LivePlayerRuntimeInfo>(StringComparer.Ordinal);
        foreach (var player in runtimePlayers)
            runtimeById[player.SteamId] = player;

        var result = new List<LiveMatchPlayerPayload>(MaxPlayerStatsCount);
        var added = new HashSet<string>(StringComparer.Ordinal);

        if (snapshot != null)
        {
            foreach (var p in snapshot.Players)
            {
                if (result.Count >= MaxPlayerStatsCount || !DigitsRegex.IsMatch(p.SteamId))
                    continue;

                runtimeById.TryGetValue(p.SteamId, out var runtime);
                var apiTeam = p.ApiTeam is "team1" or "team2" ? p.ApiTeam : ResolveApiTeam(config, p.SteamId);
                result.Add(new LiveMatchPlayerPayload
                {
                    SteamId = p.SteamId,
                    Name = Truncate(!string.IsNullOrWhiteSpace(runtime?.Name) ? runtime.Name : p.Name, 120),
                    ApiTeam = apiTeam,
                    Kills = Math.Max(0, p.Kills),
                    Deaths = Math.Max(0, p.Deaths),
                    Assists = Math.Max(0, p.Assists),
                    Headshots = Math.Max(0, p.Headshots),
                    Damage = Math.Max(0, p.Damage),
                    Plants = Math.Max(0, p.Plants),
                    Defuses = Math.Max(0, p.Defuses),
                    RoundsWon = Math.Max(0, p.RoundsWon),
                    RoundsLost = Math.Max(0, p.RoundsLost),
                    Mvps = Math.Max(0, p.Mvps),
                    Alive = runtime != null ? runtime.Alive && runtime.Connected : null
                });
                added.Add(p.SteamId);
            }
        }
        else
        {
            void AddRosterTeam(Dictionary<string, string> roster, string apiTeam)
            {
                foreach (var entry in roster)
                {
                    if (result.Count >= MaxPlayerStatsCount || !DigitsRegex.IsMatch(entry.Key) || !added.Add(entry.Key))
                        continue;

                    runtimeById.TryGetValue(entry.Key, out var runtime);
                    result.Add(new LiveMatchPlayerPayload
                    {
                        SteamId = entry.Key,
                        Name = Truncate(!string.IsNullOrWhiteSpace(runtime?.Name) ? runtime.Name : entry.Value, 120),
                        ApiTeam = apiTeam,
                        Kills = 0,
                        Deaths = 0,
                        Assists = 0,
                        Headshots = 0,
                        Damage = 0,
                        Plants = 0,
                        Defuses = 0,
                        RoundsWon = 0,
                        RoundsLost = 0,
                        Mvps = 0,
                        Alive = runtime != null ? runtime.Alive && runtime.Connected : null
                    });
                }
            }

            AddRosterTeam(config.Team1.Players, "team1");
            AddRosterTeam(config.Team2.Players, "team2");
        }

        return result;
    }

    private static string? ResolveApiTeam(MatchApiResponse config, string steamId)
    {
        if (config.Team1.Players.ContainsKey(steamId)) return "team1";
        if (config.Team2.Players.ContainsKey(steamId)) return "team2";
        return null;
    }

    private static LiveMatchMvpPayload? ResolveMvp(RankMatchSnapshot? snapshot)
    {
        if (snapshot == null || snapshot.Players.Count == 0)
            return null;

        var best = snapshot.Players
            .Where(p => DigitsRegex.IsMatch(p.SteamId) && !string.IsNullOrWhiteSpace(p.Name))
            .OrderByDescending(p => p.Mvps)
            .ThenByDescending(p => p.Kills)
            .ThenByDescending(p => p.Damage)
            .ThenBy(p => p.Deaths)
            .FirstOrDefault();

        return best == null
            ? null
            : new LiveMatchMvpPayload
            {
                SteamId = best.SteamId,
                Name = Truncate(best.Name, 120) ?? best.SteamId
            };
    }

    private static string ComputeFingerprint(LiveMatchStatePayload payload)
    {
        var sb = new StringBuilder(256);
        sb.Append(payload.RoomId).Append('|')
          .Append(payload.ServerId).Append('|')
          .Append(payload.Map ?? string.Empty).Append('|')
          .Append(payload.Status).Append('|')
          .Append(payload.Round).Append('|')
          .Append(payload.ScoreSynced).Append('|')
          .Append(payload.TeamA.Score).Append(':').Append(payload.TeamA.Side).Append('|')
          .Append(payload.TeamB.Score).Append(':').Append(payload.TeamB.Side).Append('|')
          .Append(payload.WinnerTeam ?? string.Empty).Append('|')
          .Append(payload.Mvp?.SteamId ?? string.Empty);

        if (payload.PlayerStats != null)
        {
            foreach (var p in payload.PlayerStats)
            {
                sb.Append(';').Append(p.SteamId).Append(':')
                  .Append(p.Kills).Append('/').Append(p.Deaths).Append('/').Append(p.Assists)
                  .Append('/').Append(p.Headshots).Append('/').Append(p.Damage)
                  .Append('/').Append(p.Plants).Append('/').Append(p.Defuses)
                  .Append('/').Append(p.RoundsWon).Append('/').Append(p.RoundsLost)
                  .Append('/').Append(p.Mvps).Append('/').Append(p.Alive);
            }
        }

        return sb.ToString();
    }

    private string GetCheckpointPath(long serverId, string matchId)
        => Path.Combine(_stateDirectory, $"seq_{serverId}_{matchId}.json");

    private LiveSequenceCheckpoint? LoadCheckpointSafe(long serverId, string matchId)
    {
        try
        {
            var path = GetCheckpointPath(serverId, matchId);
            if (!File.Exists(path))
                return null;

            return JsonSerializer.Deserialize<LiveSequenceCheckpoint>(File.ReadAllText(path, Encoding.UTF8));
        }
        catch
        {
            return null;
        }
    }

    private void PersistCheckpointSafe(LiveSequenceCheckpoint checkpoint)
    {
        try
        {
            Directory.CreateDirectory(_stateDirectory);
            var path = GetCheckpointPath(checkpoint.ServerId, checkpoint.MatchId);
            var temp = path + ".tmp";
            var json = JsonSerializer.Serialize(checkpoint, CheckpointJsonOptions);
            File.WriteAllText(temp, json, Encoding.UTF8);
            File.Move(temp, path, overwrite: true);
        }
        catch
        {
            // Nao interrompe a partida se o disco estiver temporariamente indisponivel.
        }
    }

    private void EnsurePeriodicTimer()
    {
        if (!_startPeriodicTimerAutomatically || _periodicTimer != null)
            return;

        var interval = Math.Max(5, _options.SyncIntervalSeconds);
        _periodicTimer = _gameStateProvider.ScheduleRepeating(interval, TriggerPeriodicSyncTick);
    }

    private void StopPeriodicTimer()
    {
        var timer = _periodicTimer;
        _periodicTimer = null;
        timer?.Dispose();
    }

    private void LogThrottledError(string message)
    {
        var now = DateTime.UtcNow;
        if (!_options.Debug && (now - _lastErrorLogUtc) < TimeSpan.FromSeconds(60))
            return;

        _lastErrorLogUtc = now;
        Console.WriteLine($"[BRICS] [LIVE STATE] {message}");
    }

    private void DebugLog(string message)
    {
        if (_options.Debug)
            Console.WriteLine($"[BRICS] [LIVE STATE] {message}");
    }

    private static string? NormalizeMap(string? mapName)
    {
        var trimmed = mapName?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(trimmed))
            return null;
        if (trimmed.Length > 64)
            trimmed = trimmed[..64];
        return SafeMapRegex.IsMatch(trimmed) ? trimmed : null;
    }

    private static string? Truncate(string? value, int maxLength)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
            return null;
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }

    private static TimeSpan DefaultRetryDelay(int attempt) => attempt switch
    {
        <= 1 => TimeSpan.FromSeconds(1),
        2 => TimeSpan.FromSeconds(2),
        _ => TimeSpan.FromSeconds(4)
    };

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
            return;
        _disposed = true;
        _acceptingEvents = false;
        StopPeriodicTimer();

        if (_worker != null)
        {
            // Janela curta para drenar eventuais estados terminais ja enfileirados antes do cancelamento.
            var hasPendingTerminal = false;
            lock (_queueLock)
            {
                hasPendingTerminal = _queue.Any(item => item.IsTerminal);
            }

            if (hasPendingTerminal)
            {
                var drainDeadline = DateTime.UtcNow.AddSeconds(2);
                while (DateTime.UtcNow < drainDeadline)
                {
                    lock (_queueLock)
                    {
                        if (!_queue.Any(item => item.IsTerminal))
                            break;
                    }
                    await Task.Delay(25).ConfigureAwait(false);
                }
            }

            await _stop.CancelAsync().ConfigureAwait(false);
            try { await _worker.ConfigureAwait(false); }
            catch (OperationCanceledException) { }

            // Se ainda restar um estado final nao enviado ao encerrar, preserva em arquivo de fallback.
            List<QueuedItem> remaining;
            lock (_queueLock)
            {
                remaining = _queue.Where(item => item.IsTerminal && item.Payload.Status == "finished").ToList();
                _queue.Clear();
            }

            foreach (var item in remaining)
                _apiClient?.SaveFinalFallback(item.Payload, "shutdown_pending");
        }

        _apiClient?.Dispose();
    }
}
