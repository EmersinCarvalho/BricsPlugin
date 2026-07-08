using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;

namespace Brics.Managers;

public class GameEventManager
{
    private readonly BasePlugin _plugin;
    private readonly IMatchManager? _matchManager;
    private readonly IKnifeRoundManager? _knifeRoundManager;
    private readonly IMatchRoundLiveManager? _matchRoundLiveManager;
    private readonly IWarmupManager? _warmupManager;
    private readonly IRankStatsManager? _rankStatsManager;
    private bool _resettingAfterLiveEnd;

    public GameEventManager(
        BasePlugin plugin,
        IMatchManager? matchManager,
        IKnifeRoundManager? knifeRoundManager,
        IMatchRoundLiveManager? matchRoundLiveManager,
        IWarmupManager? warmupManager,
        IRankStatsManager? rankStatsManager = null)
    {
        _plugin = plugin;
        _matchManager = matchManager;
        _knifeRoundManager = knifeRoundManager;
        _matchRoundLiveManager = matchRoundLiveManager;
        _warmupManager = warmupManager;
        _rankStatsManager = rankStatsManager;
    }

    public HookResult OnRoundEnd(EventRoundEnd @event)
    {
        _rankStatsManager?.RecordRoundEnd(@event);

        if (_knifeRoundManager == null || !_knifeRoundManager.IsActive)
            return HookResult.Continue;

        var winner = (CsTeam)@event.Winner;
        Server.NextFrame(() => _knifeRoundManager.OnRoundEnd(winner));

        return HookResult.Continue;
    }

    public HookResult OnMatchEnd()
    {
        if (_matchRoundLiveManager?.IsLive != true || _resettingAfterLiveEnd)
            return HookResult.Continue;

        _resettingAfterLiveEnd = true;
        Server.PrintToChatAll($" {ChatColors.Gold}[BRICS]{ChatColors.Default} Partida finalizada. Voltando ao aquecimento...");
        Console.WriteLine("[Brics] [Live] Fim da partida detectado. Reset automatico em 8 segundos.");
        _ = _rankStatsManager?.FinishAndSendAsync();
        _matchRoundLiveManager.StopLive();

        _plugin.AddTimer(8.0f, () =>
        {
            MatchResetManager.ResetToInitialState(
                _matchManager,
                _warmupManager,
                _knifeRoundManager,
                _matchRoundLiveManager,
                "[BRICS] Partida finalizada. Reiniciando aquecimento...",
                announce: false);

            _resettingAfterLiveEnd = false;
        });

        return HookResult.Continue;
    }

    public HookResult OnItemPurchase(EventItemPurchase @event, GameEventInfo info)
    {
        return _warmupManager?.OnItemPurchase(@event, info) ?? HookResult.Continue;
    }

    public HookResult OnRoundStart()
    {
        _matchRoundLiveManager?.OnRoundStart();
        return HookResult.Continue;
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
