using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Brics.Managers;

namespace Brics.Commands;

/// <summary>
/// Forca o inicio da faca enquanto o servidor aguarda os jogadores da partida.
/// </summary>
public class FrrCommands
{
    private readonly IBeforeKnifeRoundManager? _beforeKnifeRoundManager;
    private readonly ICargoManager? _cargoManager;

    public FrrCommands(
        IBeforeKnifeRoundManager? beforeKnifeRoundManager,
        ICargoManager? cargoManager)
    {
        _beforeKnifeRoundManager = beforeKnifeRoundManager;
        _cargoManager = cargoManager;
    }

    public HookResult ProcessFrrCommand(CCSPlayerController? player, string mensagem)
    {
        if (!mensagem.Equals("!frr", StringComparison.OrdinalIgnoreCase))
            return HookResult.Continue;

        if (player == null || !player.IsValid)
            return HookResult.Continue;

        if (!IsAdmin(player))
        {
            player.PrintToChat($" {ChatColors.Red}[BRICS]{ChatColors.Default} Apenas administradores podem usar este comando!");
            return HookResult.Handled;
        }

        if (_beforeKnifeRoundManager?.ForceStartKnifeRound() != true)
        {
            player.PrintToChat($" {ChatColors.Red}[BRICS]{ChatColors.Default} O servidor nao esta aguardando jogadores para a faca.");
            return HookResult.Handled;
        }

        Server.PrintToChatAll($" {ChatColors.Gold}[BRICS]{ChatColors.Default} Administrador {ChatColors.Yellow}{player.PlayerName}{ChatColors.Default} forcou o inicio do round de faca.");
        Console.WriteLine($"[Brics] [BeforeKnife] Inicio forcado por {player.PlayerName}");
        return HookResult.Handled;
    }

    private bool IsAdmin(CCSPlayerController player)
    {
        if (_cargoManager == null)
            return true;

        var cargoId = _cargoManager.GetPlayerRank(player.SteamID.ToString());
        return cargoId == 3 || cargoId == 4 || cargoId == 6;
    }
}
