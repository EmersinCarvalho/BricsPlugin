using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Brics.Models;

namespace Brics.Managers;

public interface IMvpMusicRoundHandler
{
    void OnRoundStart();
    HookResult OnRoundMvp(EventRoundMvp @event);
}

public class GameEventManager
{
    private readonly BasePlugin _plugin;
    private readonly IMatchManager? _matchManager;
    private readonly IKnifeRoundManager? _knifeRoundManager;
    private readonly IMatchRoundLiveManager? _matchRoundLiveManager;
    private readonly IWarmupManager? _warmupManager;
    private readonly IRankStatsManager? _rankStatsManager;
    private bool _resettingAfterLiveEnd;
    private readonly RoomCloseManager? _roomCloseManager;
    private readonly IMvpMusicRoundHandler? _mvpMusicModule;
    private readonly ILiveMatchStateManager? _liveMatchStateManager;
    private readonly CancellationTokenSource _stop = new();

    public GameEventManager(
        BasePlugin plugin,
        IMatchManager? matchManager,
        IKnifeRoundManager? knifeRoundManager,
        IMatchRoundLiveManager? matchRoundLiveManager,
        IWarmupManager? warmupManager,
        IRankStatsManager? rankStatsManager = null,
        RoomCloseManager? roomCloseManager = null,
        IMvpMusicRoundHandler? mvpMusicModule = null,
        ILiveMatchStateManager? liveMatchStateManager = null)
    {
        _plugin = plugin;
        _matchManager = matchManager;
        _knifeRoundManager = knifeRoundManager;
        _matchRoundLiveManager = matchRoundLiveManager;
        _warmupManager = warmupManager;
        _rankStatsManager = rankStatsManager;
        _roomCloseManager = roomCloseManager;
        _mvpMusicModule = mvpMusicModule;
        _liveMatchStateManager = liveMatchStateManager;
    }

    public HookResult OnRoundEnd(EventRoundEnd @event)
    {
        _rankStatsManager?.RecordRoundEnd(@event);

        if (_knifeRoundManager?.IsActive != true &&
            _matchRoundLiveManager?.IsLive == true &&
            _matchRoundLiveManager.HasLiveStarted)
        {
            _liveMatchStateManager?.QueueRoundEndUpdate();
        }

        if (_knifeRoundManager == null || !_knifeRoundManager.IsActive)
            return HookResult.Continue;

        _knifeRoundManager.OnRoundEnd((CsTeam)@event.Winner);

        return HookResult.Continue;
    }

    public HookResult OnMatchEnd()
    {
        if (_matchRoundLiveManager?.IsLive != true || !_matchRoundLiveManager.HasLiveStarted || _resettingAfterLiveEnd)
            return HookResult.Continue;

        var endedMix = _matchManager?.GetCurrentMix();
        var payload = RoomClosePayload.Capture(endedMix);
        if (payload == null || _roomCloseManager == null)
        {
            Console.WriteLine("[Brics] [RoomClose] Fim ignorado: identidade ausente/invalida ou serie sem encerramento definitivo suportado.");
            return HookResult.Continue;
        }

        _resettingAfterLiveEnd = true;
        Server.PrintToChatAll($" {ChatColors.Gold}[BRICS]{ChatColors.Default} Partida finalizada. Voltando ao aquecimento...");
        // Captura snapshot final sincronamente ANTES de FinishAndSendAsync() resetar o RankStatsManager.
        _liveMatchStateManager?.QueueMatchFinished();
        // FinishAndSendAsync captures all players/stats synchronously before its first await.
        _ = _rankStatsManager?.FinishAndSendAsync();
        _ = Task.Run(() => PersistEndAsync(payload, endedMix!));

        return HookResult.Continue;
    }

    private async Task PersistEndAsync(RoomClosePayload payload, MixState endedMix)
    {
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                try
                {
                    await _roomCloseManager!.EnqueueAsync(payload);
                    break;
                }
                catch (OperationCanceledException) { return; }
                catch (Exception ex)
                {
                    Console.WriteLine($"[Brics] [RoomClose] matchid={payload.MatchId} servidor_id={payload.ServerId} " +
                        $"codigo=OUTBOX_WRITE_FAILED tipo={ex.GetType().Name}; estado local preservado. Nova tentativa em 5s.");
                    await Task.Delay(TimeSpan.FromSeconds(5), _stop.Token);
                }
            }

            if (_stop.IsCancellationRequested)
                return;
            Server.NextFrame(() =>
            {
                if (_stop.IsCancellationRequested)
                    return;
                if (!ReferenceEquals(_matchManager?.GetCurrentMix(), endedMix))
                {
                    _resettingAfterLiveEnd = false;
                    return;
                }
                _matchRoundLiveManager?.StopLive();
                Console.WriteLine("[Brics] [Live] Encerramento persistido. Reset automatico em 8 segundos.");
                _plugin.AddTimer(8.0f, () =>
                {
                    if (_stop.IsCancellationRequested)
                        return;
                    // An admin may have cancelled A and loaded B while persistence/reset waited.
                    if (ReferenceEquals(_matchManager?.GetCurrentMix(), endedMix))
                    {
                        MatchResetManager.ResetToInitialState(
                            _matchManager, _warmupManager, _knifeRoundManager, _matchRoundLiveManager,
                            "[BRICS] Partida finalizada. Reiniciando aquecimento...", announce: false);
                        _liveMatchStateManager?.OnMatchReset();
                    }
                    _resettingAfterLiveEnd = false;
                });
            });
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested) { }
    }

    public void Stop() => _stop.Cancel();

    public HookResult OnItemPurchase(EventItemPurchase @event, GameEventInfo info)
    {
        return _warmupManager?.OnItemPurchase(@event, info) ?? HookResult.Continue;
    }

    public HookResult OnRoundStart()
    {
        _matchRoundLiveManager?.OnRoundStart();
        if (_matchRoundLiveManager?.IsLive == true && _matchRoundLiveManager.HasLiveStarted)
            _liveMatchStateManager?.OnRoundStart();
        _mvpMusicModule?.OnRoundStart();
        return HookResult.Continue;
    }

    public HookResult OnRoundMvp(EventRoundMvp @event)
    {
        // Durante a faca, deixe o CS2 tratar o MVP sem agendar audio em entidades do round.
        if (_knifeRoundManager?.IsActive == true)
            return HookResult.Continue;

        _rankStatsManager?.RecordRoundMvp(@event);
        return _mvpMusicModule?.OnRoundMvp(@event) ?? HookResult.Continue;
    }

    public HookResult OnPlayerDeath(EventPlayerDeath @event)
    {
        _rankStatsManager?.RecordPlayerDeath(@event);
        return HookResult.Continue;
    }

    public HookResult OnPlayerHurt(EventPlayerHurt @event)
    {
        _rankStatsManager?.RecordPlayerHurt(@event);
        return HookResult.Continue;
    }

    public HookResult OnBombPlanted(EventBombPlanted @event)
    {
        _rankStatsManager?.RecordBombPlanted(@event);
        return HookResult.Continue;
    }

    public HookResult OnBombDefused(EventBombDefused @event)
    {
        _rankStatsManager?.RecordBombDefused(@event);
        return HookResult.Continue;
    }

    public HookResult OnTeamMenuCommand(CCSPlayerController? player)
    {
        if (player == null || !player.IsValid || player.IsBot)
            return HookResult.Continue;

        if (_knifeRoundManager?.IsActive != true && _matchRoundLiveManager?.IsLive != true)
            return HookResult.Continue;

        player.PrintToChat($" {ChatColors.Red}[BRICS]{ChatColors.Default} A troca de lado esta bloqueada nesta partida.");
        return HookResult.Handled;
    }

    public HookResult OnPlayerTeam(EventPlayerTeam @event)
    {
        var player = @event.Userid;
        if (player == null || !player.IsValid || player.IsBot)
            return HookResult.Continue;

        var newTeam = (CsTeam)@event.Team;

        if (_knifeRoundManager?.IsActive == true)
        {
            _knifeRoundManager.HandlePlayerTeamChange(player, newTeam);
            return HookResult.Continue;
        }

        if (_matchRoundLiveManager?.IsLive == true)
        {
            _matchRoundLiveManager.HandlePlayerTeamChange(player, newTeam);
            return HookResult.Continue;
        }

        return HookResult.Continue;
    }
}
