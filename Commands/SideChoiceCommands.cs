using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Brics.Managers;

namespace Brics.Commands;

public class SideChoiceCommands
{
    private readonly IKnifeRoundManager? _knifeRoundManager;

    public SideChoiceCommands(IKnifeRoundManager? knifeRoundManager)
    {
        _knifeRoundManager = knifeRoundManager;
    }

    public HookResult ProcessSideChoiceCommand(CCSPlayerController? player, string mensagem)
    {
        bool chooseCt = mensagem.Equals("!ct", StringComparison.OrdinalIgnoreCase);
        bool chooseTr = mensagem.Equals("!tr", StringComparison.OrdinalIgnoreCase);

        if (!chooseCt && !chooseTr)
            return HookResult.Continue;

        if (player == null || !player.IsValid)
            return HookResult.Continue;

        if (_knifeRoundManager == null || !_knifeRoundManager.ChooseSide(player, chooseCt))
        {
            player.PrintToChat($" {ChatColors.Red}[BRICS]{ChatColors.Default} Nao ha escolha de lado pendente.");
            return HookResult.Handled;
        }

        return HookResult.Handled;
    }
}
