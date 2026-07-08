using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Brics.Managers;

namespace Brics.Commands;

public class MixCommands
{
    private readonly IMatchManager? _matchManager;

    public MixCommands(IMatchManager? matchManager)
    {
        _matchManager = matchManager;
    }

    public HookResult ProcessMixCommand(CCSPlayerController? player, string mensagem)
    {
        if (!mensagem.Equals("!mix", StringComparison.OrdinalIgnoreCase))
            return HookResult.Continue;

        if (player == null || !player.IsValid)
            return HookResult.Continue;

        if (_matchManager == null)
        {
            player.PrintToChat($" {ChatColors.Red}[Mix]{ChatColors.Default} Sistema MIX nao esta configurado no servidor!");
            return HookResult.Handled;
        }

        string playerName = player.PlayerName ?? "Jogador";
        Server.PrintToChatAll($" {ChatColors.Green}★ {ChatColors.Yellow}{playerName}{ChatColors.Default} digitou {ChatColors.Green}!mix{ChatColors.Default} e esta {ChatColors.Green}PRONTO{ChatColors.Default}! {ChatColors.Grey}(Digite {ChatColors.Green}!mix{ChatColors.Grey} para jogar)");

        Server.NextFrame(() =>
        {
            _ = _matchManager.PlayerReadyMix(player);
        });

        return HookResult.Handled;
    }
}
