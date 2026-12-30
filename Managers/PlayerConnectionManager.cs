using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;

namespace Brics.Managers;

public class PlayerConnectionManager
{
    private readonly BasePlugin _plugin;
    private readonly IWelcomeManager? _welcomeManager;
    private readonly ICargoManager? _cargoManager;
    private readonly IWarmupManager? _warmupManager;
    private readonly IMatchManager? _matchManager;
    private readonly MvpMusicModule? _mvpMusicModule;
    private readonly ILiveMatchStateManager? _liveMatchStateManager;

    public PlayerConnectionManager(
        BasePlugin plugin,
        IWelcomeManager? welcomeManager,
        ICargoManager? cargoManager,
        IWarmupManager? warmupManager,
        IMatchManager? matchManager,
        MvpMusicModule? mvpMusicModule = null,
        ILiveMatchStateManager? liveMatchStateManager = null)
    {
        _plugin = plugin;
        _welcomeManager = welcomeManager;
        _cargoManager = cargoManager;
        _warmupManager = warmupManager;
        _matchManager = matchManager;
        _mvpMusicModule = mvpMusicModule;
        _liveMatchStateManager = liveMatchStateManager;
    }

    public void OnClientConnected(int playerSlot)
    {
        var player = Utilities.GetPlayerFromSlot(playerSlot);
        if (player == null || !player.IsValid)
            return;

        if (player.IsBot)
        {
            // O competitivo pode criar um bot depois de ler seu cfg, mesmo que
            // bot_quota ja estivesse em zero no inicio do mapa. SourceTV e preservado.
            if (!player.IsHLTV)
            {
                _plugin.AddTimer(0.1f, () =>
                    GameplayBotManager.ConfigureNoGameplayBots("conexao tardia de bot"));
            }
            return;
        }

        Console.WriteLine($"[Brics] Jogador conectado: {player.PlayerName}");

        _mvpMusicModule?.OnPlayerConnected(player);

        _warmupManager?.OnHumanPlayerConnected();
        _plugin.AddTimer(2.0f, () => _welcomeManager?.SendWelcomeMessage(player));

        if (_cargoManager == null)
            return;

        Console.WriteLine($"[Brics] Processando cargo para: {player.PlayerName}");

        var steamId = player.SteamID.ToString();
        var playerName = player.PlayerName;

        _plugin.AddTimer(2.0f, () =>
        {
            if (player == null || !player.IsValid)
                return;

            _cargoManager.ProcessPlayerRank(player, steamId, playerName);
        });
    }

    public HookResult OnPlayerConnectFull(EventPlayerConnectFull @event)
    {
        var player = @event.Userid;
        if (player == null || !player.IsValid || player.IsBot)
            return HookResult.Continue;

        Console.WriteLine($"[Brics] PlayerConnectFull: {player.PlayerName}");
        _ = _matchManager?.RefreshConnectedPlayers();
        _liveMatchStateManager?.OnPlayerConnectionChanged();
        return HookResult.Continue;
    }

    public void OnClientDisconnect(int playerSlot)
    {
        // No proximo tick o cliente ja saiu da lista usada na reconciliacao.
        _plugin.AddTimer(0.1f, () => _ = _matchManager?.RefreshConnectedPlayers());

        var player = Utilities.GetPlayerFromSlot(playerSlot);
        if (player == null || !player.IsValid || player.IsBot)
            return;

        Console.WriteLine($"[Brics] Jogador desconectado: {player.PlayerName}");
        _warmupManager?.OnHumanPlayerDisconnected();
        _liveMatchStateManager?.OnPlayerConnectionChanged();
    }
}
