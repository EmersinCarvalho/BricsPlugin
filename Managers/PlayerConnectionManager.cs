using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;

namespace Brics.Managers;

public class PlayerConnectionManager
{
    private readonly BasePlugin _plugin;
    private readonly IWelcomeManager? _welcomeManager;
    private readonly ICargoManager? _cargoManager;
    private readonly IWarmupManager? _warmupManager;

    public PlayerConnectionManager(
        BasePlugin plugin,
        IWelcomeManager? welcomeManager,
        ICargoManager? cargoManager,
        IWarmupManager? warmupManager)
    {
        _plugin = plugin;
        _welcomeManager = welcomeManager;
        _cargoManager = cargoManager;
        _warmupManager = warmupManager;
    }

    public void OnClientConnected(int playerSlot)
    {
        var player = Utilities.GetPlayerFromSlot(playerSlot);
        if (player == null || !player.IsValid || player.IsBot)
            return;

        Console.WriteLine($"[Brics] Jogador conectado: {player.PlayerName}");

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
        return HookResult.Continue;
    }

    public void OnClientDisconnect(int playerSlot)
    {
        var player = Utilities.GetPlayerFromSlot(playerSlot);
        if (player == null || !player.IsValid || player.IsBot)
            return;

        Console.WriteLine($"[Brics] Jogador desconectado: {player.PlayerName}");
        _warmupManager?.OnHumanPlayerDisconnected();
    }
}
