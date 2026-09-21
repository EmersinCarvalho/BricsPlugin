using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Brics.Managers;

namespace Brics.Commands;

public class FaltaCommands
{
    private readonly IMatchManager? _matchManager;

    public FaltaCommands(IMatchManager? matchManager)
    {
        _matchManager = matchManager;
    }

    public HookResult ProcessFaltaCommand(CCSPlayerController? player, string mensagem)
    {
        if (!mensagem.Equals("!falta", StringComparison.OrdinalIgnoreCase) &&
            !mensagem.Equals("!missing", StringComparison.OrdinalIgnoreCase))
        {
            return HookResult.Continue;
        }

        if (player == null || !player.IsValid)
            return HookResult.Continue;

        if (_matchManager == null)
        {
            player.PrintToChat($" {ChatColors.Red}[Mix]{ChatColors.Default} Sistema MIX nao esta configurado no servidor!");
            return HookResult.Handled;
        }

        var currentMix = _matchManager.GetCurrentMix();
        if (currentMix == null)
        {
            player.PrintToChat($" {ChatColors.Red}[Mix]{ChatColors.Default} Nenhum MIX em andamento!");
            return HookResult.Handled;
        }

        if (currentMix.IsStarted)
        {
            player.PrintToChat($" {ChatColors.Green}[Mix]{ChatColors.Default} A partida ja comecou!");
            return HookResult.Handled;
        }

        var missing = _matchManager.GetMissingPlayers();
        if (missing.Count == 0)
        {
            player.PrintToChat($" {ChatColors.Green}[Mix]{ChatColors.Default} Todos os jogadores estao conectados!");
        }
        else
        {
            var totalPlayers = currentMix.Configuration!.Team1.Players.Count +
                               currentMix.Configuration!.Team2.Players.Count;
            var readyCount = currentMix.PlayersReady.Count;

            player.PrintToChat($" {ChatColors.Yellow}[Mix]{ChatColors.Default} Conectados: {readyCount}/{totalPlayers}");
            player.PrintToChat($" {ChatColors.Yellow}[Mix]{ChatColors.Default} Aguardando: {string.Join(", ", missing)}");
        }

        return HookResult.Handled;
    }
}
