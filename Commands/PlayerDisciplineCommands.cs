using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Brics.Managers;

namespace Brics.Commands;

public class PlayerDisciplineCommands
{
    private readonly IPlayerDisciplineManager? _disciplineManager;
    private readonly ICargoManager? _cargoManager;

    public PlayerDisciplineCommands(IPlayerDisciplineManager? disciplineManager, ICargoManager? cargoManager)
    {
        _disciplineManager = disciplineManager;
        _cargoManager = cargoManager;
    }

    public HookResult Process(CCSPlayerController? player, string mensagem)
    {
        if (!IsDisciplineCommand(mensagem))
            return HookResult.Continue;

        if (player == null || !player.IsValid || player.IsBot)
            return HookResult.Continue;

        if (_disciplineManager == null)
        {
            player.PrintToChat($" {ChatColors.Red}[BRICS]{ChatColors.Default} Modulo de disciplina nao esta disponivel.");
            return HookResult.Handled;
        }

        if (!IsAdmin(player))
        {
            player.PrintToChat($" {ChatColors.Red}[BRICS]{ChatColors.Default} Apenas administradores podem usar este comando!");
            return HookResult.Handled;
        }

        var parsed = ParseCommand(mensagem);
        if (parsed.Command == "!advertir" || parsed.Command == "!adv")
        {
            if (string.IsNullOrWhiteSpace(parsed.Target))
            {
                player.PrintToChat($" {ChatColors.Yellow}[BRICS]{ChatColors.Default} Uso: !advertir <#userid|steamid|nome> [motivo]");
                return HookResult.Handled;
            }

            _disciplineManager.WarnPlayer(player, parsed.Target, parsed.Reason);
            return HookResult.Handled;
        }

        if (parsed.Command == "!expulsar" || parsed.Command == "!kick")
        {
            if (string.IsNullOrWhiteSpace(parsed.Target))
            {
                player.PrintToChat($" {ChatColors.Yellow}[BRICS]{ChatColors.Default} Uso: !expulsar <#userid|steamid|nome> [motivo]");
                return HookResult.Handled;
            }

            _disciplineManager.KickPlayer(player, parsed.Target, parsed.Reason);
            return HookResult.Handled;
        }

        if (parsed.Command == "!advs")
        {
            if (string.IsNullOrWhiteSpace(parsed.Target))
            {
                player.PrintToChat($" {ChatColors.Yellow}[BRICS]{ChatColors.Default} Uso: !advs <#userid|steamid|nome>");
                return HookResult.Handled;
            }

            _disciplineManager.ShowWarnings(player, parsed.Target);
            return HookResult.Handled;
        }

        if (parsed.Command == "!limparadvs")
        {
            if (string.IsNullOrWhiteSpace(parsed.Target))
            {
                player.PrintToChat($" {ChatColors.Yellow}[BRICS]{ChatColors.Default} Uso: !limparadvs <#userid|steamid|nome>");
                return HookResult.Handled;
            }

            _disciplineManager.ClearWarnings(player, parsed.Target);
            return HookResult.Handled;
        }

        return HookResult.Continue;
    }

    private bool IsAdmin(CCSPlayerController player)
    {
        if (_cargoManager == null)
            return true;

        var cargoId = _cargoManager.GetPlayerRank(player.SteamID.ToString());
        return cargoId == 3 || cargoId == 4 || cargoId == 6;
    }

    private static bool IsDisciplineCommand(string message)
    {
        return message.StartsWith("!advertir", StringComparison.OrdinalIgnoreCase) ||
               message.StartsWith("!adv", StringComparison.OrdinalIgnoreCase) ||
               message.StartsWith("!expulsar", StringComparison.OrdinalIgnoreCase) ||
               message.StartsWith("!kick", StringComparison.OrdinalIgnoreCase) ||
               message.StartsWith("!advs", StringComparison.OrdinalIgnoreCase) ||
               message.StartsWith("!limparadvs", StringComparison.OrdinalIgnoreCase);
    }

    private static ParsedDisciplineCommand ParseCommand(string message)
    {
        var parts = message.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return new ParsedDisciplineCommand(
            parts.Length > 0 ? parts[0].ToLowerInvariant() : string.Empty,
            parts.Length > 1 ? parts[1] : string.Empty,
            parts.Length > 2 ? parts[2] : string.Empty);
    }

    private sealed record ParsedDisciplineCommand(string Command, string Target, string Reason);
}
