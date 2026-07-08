using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Brics.Managers;

namespace Brics.Commands;

/// <summary>
/// Comando de restart do round de faca.
/// </summary>
public class RrCommands
{
    private readonly IKnifeRoundManager? _knifeRoundManager;

    public RrCommands(IKnifeRoundManager? knifeRoundManager)
    {
        _knifeRoundManager = knifeRoundManager;
    }

    public HookResult ProcessRrCommand(CCSPlayerController? player, string mensagem)
    {
        if (!mensagem.Equals("!rr", StringComparison.OrdinalIgnoreCase) &&
            !mensagem.Equals("!restart", StringComparison.OrdinalIgnoreCase))
        {
            return HookResult.Continue;
        }

        if (player == null || !player.IsValid)
            return HookResult.Continue;

        if (_knifeRoundManager == null || !_knifeRoundManager.RestartKnifeRound(player))
        {
            player.PrintToChat($" {ChatColors.Red}[BRICS]{ChatColors.Default} O round de faca nao esta ativo.");
            return HookResult.Handled;
        }

        return HookResult.Handled;
    }
}
