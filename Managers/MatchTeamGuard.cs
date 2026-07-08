using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Brics.Models;

namespace Brics.Managers;

public static class MatchTeamGuard
{
    private const int MaxPlayersPerTeam = 5;

    public static void Enforce(MatchApiResponse config, bool team1IsCT, string context)
    {
        var team1Players = config.Team1.Players.Keys.Take(MaxPlayersPerTeam).ToHashSet(StringComparer.Ordinal);
        var team2Players = config.Team2.Players.Keys.Take(MaxPlayersPerTeam).ToHashSet(StringComparer.Ordinal);

        foreach (var player in Utilities.GetPlayers())
        {
            if (player == null || !player.IsValid)
                continue;

            // Bots e jogadores externos sao removidos antes da faca. Nao tente
            // destruir controladores durante as chamadas repetidas de Enforce:
            // o kick e assincrono no Engine2 e a entidade ainda pode aparecer
            // em Utilities.GetPlayers() na chamada seguinte.
            if (player.IsBot)
                continue;

            var steamId = player.SteamID.ToString();
            var correctTeam = GetCorrectTeam(steamId, team1Players, team2Players, team1IsCT);
            if (correctTeam == CsTeam.None)
                continue;

            if (player.Team != correctTeam)
                player.ChangeTeam(correctTeam);
        }
    }

    private static CsTeam GetCorrectTeam(
        string steamId,
        HashSet<string> team1Players,
        HashSet<string> team2Players,
        bool team1IsCT)
    {
        if (team1Players.Contains(steamId))
            return team1IsCT ? CsTeam.CounterTerrorist : CsTeam.Terrorist;

        if (team2Players.Contains(steamId))
            return team1IsCT ? CsTeam.Terrorist : CsTeam.CounterTerrorist;

        return CsTeam.None;
    }

}
