using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Brics.Managers;

namespace Brics.Commands;

public class PauseCommands
{
    private readonly ICargoManager? _cargoManager;
    private readonly ILiveMatchStateManager? _liveMatchStateManager;

    public PauseCommands(ICargoManager? cargoManager, ILiveMatchStateManager? liveMatchStateManager = null)
    {
        _cargoManager = cargoManager;
        _liveMatchStateManager = liveMatchStateManager;
    }

    public HookResult ProcessPauseCommand(CCSPlayerController? player, string mensagem)
    {
        var isPause = mensagem.Equals("!pause", StringComparison.OrdinalIgnoreCase);
        var isUnpause = mensagem.Equals("!unpause", StringComparison.OrdinalIgnoreCase);

        if (!isPause && !isUnpause)
            return HookResult.Continue;

        if (player == null || !player.IsValid)
            return HookResult.Continue;

        if (!IsAdmin(player))
        {
            player.PrintToChat($" {ChatColors.Red}[BRICS]{ChatColors.Default} Apenas administradores podem usar este comando!");
            return HookResult.Handled;
        }

        if (isPause)
        {
            Server.ExecuteCommand("mp_pause_match");
            _liveMatchStateManager?.QueuePauseStateChanged(true);
            Server.PrintToChatAll($" {ChatColors.Gold}[BRICS]{ChatColors.Default} Partida pausada por {ChatColors.Yellow}{player.PlayerName}{ChatColors.Default}.");
        }
        else
        {
            Server.ExecuteCommand("mp_unpause_match");
            _liveMatchStateManager?.QueuePauseStateChanged(false);
            Server.PrintToChatAll($" {ChatColors.Gold}[BRICS]{ChatColors.Default} Partida retomada por {ChatColors.Yellow}{player.PlayerName}{ChatColors.Default}.");
        }

        return HookResult.Handled;
    }

    private bool IsAdmin(CCSPlayerController player)
    {
        if (_cargoManager == null)
            return true;

        var cargoId = _cargoManager.GetPlayerRank(player.SteamID.ToString());
        return cargoId == 6;
    }
}
