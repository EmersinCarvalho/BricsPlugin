using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API;

namespace Brics.Managers;

public class MatchMapFlowManager
{
    private const string WarmupMap = "de_mirage";
    private readonly BasePlugin _plugin;
    private readonly IMatchManager? _matchManager;
    private readonly IWarmupManager? _warmupManager;
    private readonly ILiveMatchStateManager? _liveMatchStateManager;

    public MatchMapFlowManager(BasePlugin plugin, IMatchManager? matchManager, IWarmupManager? warmupManager, ILiveMatchStateManager? liveMatchStateManager = null)
    {
        _plugin = plugin;
        _matchManager = matchManager;
        _warmupManager = warmupManager;
        _liveMatchStateManager = liveMatchStateManager;
    }

    public void OnMapStart(string mapName)
    {
        Console.WriteLine($"[Brics] OnMapStart: {mapName}");
        _matchManager?.SetCurrentMap(mapName);

        if (_matchManager?.TryLoadSavedMixState() == true)
        {
            var restoredMix = _matchManager.GetCurrentMix();
            if (restoredMix != null)
                _liveMatchStateManager?.OnMatchLoaded(restoredMix, mapName);

            if (restoredMix?.IsStarted == true)
            {
                _matchManager.ContinueStartedMatchAfterMapLoad();
                return;
            }

            Console.WriteLine("[Brics] [Mix] Estado restaurado. Aguardando os jogadores da partida.");
        }

        if (!string.Equals(mapName, WarmupMap, StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine($"[Brics] [Warmup] Mudando para mapa fixo do mata-mata: {WarmupMap}");
            Server.ExecuteCommand("game_type 1");
            Server.ExecuteCommand("game_mode 2");
            _plugin.AddTimer(1.0f, () => Server.ExecuteCommand($"changelevel {WarmupMap}"));
            return;
        }

        _matchManager?.StartMatchSearch();
        _plugin.AddTimer(3.0f, () => _warmupManager?.StartWarmup());
    }
}
