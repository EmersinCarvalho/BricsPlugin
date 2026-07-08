using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Brics.Managers;

namespace Brics.Commands;

public class CancelarCommands
{
    private readonly IMatchManager? _matchManager;
    private readonly ICargoManager? _cargoManager;
    private readonly IWarmupManager? _warmupManager;
    private readonly IKnifeRoundManager? _knifeRoundManager;
    private readonly IMatchRoundLiveManager? _matchRoundLiveManager;

    public CancelarCommands(
        IMatchManager? matchManager,
        ICargoManager? cargoManager,
        IWarmupManager? warmupManager,
        IKnifeRoundManager? knifeRoundManager = null,
        IMatchRoundLiveManager? matchRoundLiveManager = null)
    {
        _matchManager = matchManager;
        _cargoManager = cargoManager;
        _warmupManager = warmupManager;
        _knifeRoundManager = knifeRoundManager;
        _matchRoundLiveManager = matchRoundLiveManager;
    }

    public HookResult ProcessCancelarCommand(CCSPlayerController? player, string mensagem)
    {
        if (!mensagem.Equals("!cancelar", StringComparison.OrdinalIgnoreCase))
            return HookResult.Continue;

        if (player == null || !player.IsValid)
            return HookResult.Continue;

        if (_cargoManager != null)
        {
            var cargoId = _cargoManager.GetPlayerRank(player.SteamID.ToString());
            if (cargoId == null || cargoId != 6)
            {
                player.PrintToChat($" {ChatColors.Red}[BRICS]{ChatColors.Default} Apenas administradores podem usar este comando!");
                return HookResult.Handled;
            }
        }

        Server.PrintToChatAll($" {ChatColors.Red}[BRICS]{ChatColors.Default} Partida cancelada por {ChatColors.Gold}{player.PlayerName}{ChatColors.Default}. Reiniciando aquecimento...");
        Console.WriteLine($"[Brics] Partida cancelada por {player.PlayerName}");

        MatchResetManager.ResetToInitialState(
            _matchManager,
            _warmupManager,
            _knifeRoundManager,
            _matchRoundLiveManager,
            $"Partida cancelada por {player.PlayerName}",
            announce: false);

        return HookResult.Handled;
    }
}
