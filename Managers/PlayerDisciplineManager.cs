using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;

namespace Brics.Managers;

public interface IPlayerDisciplineManager
{
    int MaxWarnings { get; }
    void WarnPlayer(CCSPlayerController admin, string targetExpression, string reason);
    void KickPlayer(CCSPlayerController admin, string targetExpression, string reason);
    void ShowWarnings(CCSPlayerController admin, string targetExpression);
    void ClearWarnings(CCSPlayerController admin, string targetExpression);
}

public class PlayerDisciplineManager : IPlayerDisciplineManager
{
    private readonly Dictionary<string, List<PlayerWarning>> _warnings = new(StringComparer.Ordinal);

    public int MaxWarnings { get; } = 3;

    public void WarnPlayer(CCSPlayerController admin, string targetExpression, string reason)
    {
        if (!TryResolvePlayer(admin, targetExpression, out var target))
            return;

        var steamId = target.SteamID.ToString();
        if (!_warnings.TryGetValue(steamId, out var playerWarnings))
        {
            playerWarnings = new List<PlayerWarning>();
            _warnings[steamId] = playerWarnings;
        }

        var warning = new PlayerWarning(
            target.PlayerName,
            admin.PlayerName,
            string.IsNullOrWhiteSpace(reason) ? "Sem motivo informado" : reason,
            DateTime.Now);

        playerWarnings.Add(warning);
        var count = playerWarnings.Count;

        Server.PrintToChatAll($" {ChatColors.Gold}[BRICS]{ChatColors.Default} {ChatColors.Yellow}{target.PlayerName}{ChatColors.Default} recebeu advertencia de {ChatColors.Gold}{admin.PlayerName}{ChatColors.Default}. ({count}/{MaxWarnings})");
        target.PrintToChat($" {ChatColors.Red}[BRICS]{ChatColors.Default} Advertencia: {warning.Reason}");
        Console.WriteLine($"[Brics] [Discipline] {target.PlayerName} advertido por {admin.PlayerName}: {warning.Reason} ({count}/{MaxWarnings})");

        if (count < MaxWarnings)
            return;

        Server.PrintToChatAll($" {ChatColors.Red}[BRICS]{ChatColors.Default} {target.PlayerName} atingiu {MaxWarnings} advertencias e sera expulso.");
        KickResolvedPlayer(target, $"Atingiu {MaxWarnings} advertencias");
        _warnings.Remove(steamId);
    }

    public void KickPlayer(CCSPlayerController admin, string targetExpression, string reason)
    {
        if (!TryResolvePlayer(admin, targetExpression, out var target))
            return;

        var kickReason = string.IsNullOrWhiteSpace(reason) ? "Expulso por administrador" : reason;
        Server.PrintToChatAll($" {ChatColors.Red}[BRICS]{ChatColors.Default} {target.PlayerName} foi expulso por {ChatColors.Gold}{admin.PlayerName}{ChatColors.Default}.");
        target.PrintToChat($" {ChatColors.Red}[BRICS]{ChatColors.Default} Voce foi expulso. Motivo: {kickReason}");
        Console.WriteLine($"[Brics] [Discipline] {target.PlayerName} expulso por {admin.PlayerName}: {kickReason}");
        KickResolvedPlayer(target, kickReason);
    }

    public void ShowWarnings(CCSPlayerController admin, string targetExpression)
    {
        if (!TryResolvePlayer(admin, targetExpression, out var target))
            return;

        var steamId = target.SteamID.ToString();
        if (!_warnings.TryGetValue(steamId, out var playerWarnings) || playerWarnings.Count == 0)
        {
            admin.PrintToChat($" {ChatColors.Green}[BRICS]{ChatColors.Default} {target.PlayerName} nao possui advertencias.");
            return;
        }

        admin.PrintToChat($" {ChatColors.Gold}[BRICS]{ChatColors.Default} Advertencias de {target.PlayerName}: {playerWarnings.Count}/{MaxWarnings}");
        foreach (var warning in playerWarnings.TakeLast(3))
            admin.PrintToChat($" {ChatColors.Yellow}- {warning.CreatedAt:HH:mm}{ChatColors.Default} {warning.Reason} ({warning.AdminName})");
    }

    public void ClearWarnings(CCSPlayerController admin, string targetExpression)
    {
        if (!TryResolvePlayer(admin, targetExpression, out var target))
            return;

        _warnings.Remove(target.SteamID.ToString());
        Server.PrintToChatAll($" {ChatColors.Gold}[BRICS]{ChatColors.Default} Advertencias de {target.PlayerName} foram limpas por {admin.PlayerName}.");
        Console.WriteLine($"[Brics] [Discipline] Advertencias de {target.PlayerName} limpas por {admin.PlayerName}");
    }

    private static bool TryResolvePlayer(CCSPlayerController admin, string expression, out CCSPlayerController target)
    {
        target = null!;

        if (string.IsNullOrWhiteSpace(expression))
        {
            admin.PrintToChat($" {ChatColors.Red}[BRICS]{ChatColors.Default} Informe o jogador.");
            return false;
        }

        var players = Utilities.GetPlayers()
            .Where(player => player != null && player.IsValid && !player.IsBot)
            .ToList();

        List<CCSPlayerController> matches;
        if (expression.StartsWith("#") && int.TryParse(expression[1..], out var userId))
        {
            matches = players.Where(player => player.UserId == userId).ToList();
        }
        else if (ulong.TryParse(expression, out var steamId))
        {
            matches = players.Where(player => player.SteamID == steamId).ToList();
        }
        else
        {
            matches = players
                .Where(player => player.PlayerName.Equals(expression, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (matches.Count == 0)
            {
                matches = players
                    .Where(player => player.PlayerName.Contains(expression, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }
        }

        if (matches.Count == 0)
        {
            admin.PrintToChat($" {ChatColors.Red}[BRICS]{ChatColors.Default} Jogador nao encontrado.");
            return false;
        }

        if (matches.Count > 1)
        {
            var names = string.Join(", ", matches.Take(5).Select(player => player.PlayerName));
            admin.PrintToChat($" {ChatColors.Yellow}[BRICS]{ChatColors.Default} Mais de um jogador encontrado: {names}");
            return false;
        }

        target = matches[0];
        return true;
    }

    private static void KickResolvedPlayer(CCSPlayerController target, string reason)
    {
        try
        {
            Server.ExecuteCommand($"kickid {target.UserId}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Brics] [Discipline] Erro ao expulsar {target.PlayerName}: {ex.Message} | Motivo: {reason}");
        }
    }

    private sealed record PlayerWarning(string PlayerName, string AdminName, string Reason, DateTime CreatedAt);
}
