using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Brics.Models;

namespace Brics.Managers;

public interface IRankStatsManager
{
    bool IsTracking { get; }
    void StartMatch(MatchApiResponse config, bool team1IsCT);
    void RecordPlayerDeath(EventPlayerDeath @event);
    void RecordPlayerHurt(EventPlayerHurt @event);
    void RecordBombPlanted(EventBombPlanted @event);
    void RecordBombDefused(EventBombDefused @event);
    void RecordRoundEnd(EventRoundEnd @event);
    Task FinishAndSendAsync();
    void Reset();
}

public class RankStatsManager : IRankStatsManager
{
    private readonly IRankApiClient _rankApiClient;
    private readonly bool _enabled;
    private RankMatchPayload? _currentMatch;
    private MatchApiResponse? _matchConfig;
    private bool _team1IsCT;

    public bool IsTracking => _enabled && _currentMatch != null;

    public RankStatsManager(IRankApiClient rankApiClient, bool enabled)
    {
        _rankApiClient = rankApiClient;
        _enabled = enabled;
    }

    public void StartMatch(MatchApiResponse config, bool team1IsCT)
    {
        if (!_enabled)
            return;

        _matchConfig = config;
        _team1IsCT = team1IsCT;
        _currentMatch = new RankMatchPayload
        {
            MatchId = config.MatchId,
            Map = config.MapList.FirstOrDefault() ?? string.Empty,
            Team1Name = config.Team1.Name,
            Team2Name = config.Team2.Name,
            Team1IsCtStart = team1IsCT,
            StartedAt = DateTime.UtcNow
        };

        foreach (var player in config.Team1.Players)
            EnsurePlayer(player.Key, player.Value, "team1");

        foreach (var player in config.Team2.Players)
            EnsurePlayer(player.Key, player.Value, "team2");

        Console.WriteLine($"[Brics] [Ranks] Coleta iniciada para match #{config.MatchId}");
    }

    public void RecordPlayerDeath(EventPlayerDeath @event)
    {
        if (!IsTracking)
            return;

        var victim = @event.Userid;
        var attacker = @event.Attacker;
        var assister = @event.Assister;

        if (victim != null && victim.IsValid && !victim.IsBot)
            EnsurePlayer(victim).Deaths++;

        if (attacker != null && attacker.IsValid && !attacker.IsBot && !IsSamePlayer(attacker, victim))
        {
            var attackerStats = EnsurePlayer(attacker);
            attackerStats.Kills++;

            if (@event.Headshot)
                attackerStats.Headshots++;
        }

        if (assister != null && assister.IsValid && !assister.IsBot && !IsSamePlayer(assister, attacker) && !IsSamePlayer(assister, victim))
            EnsurePlayer(assister).Assists++;
    }

    public void RecordPlayerHurt(EventPlayerHurt @event)
    {
        if (!IsTracking)
            return;

        var attacker = @event.Attacker;
        var victim = @event.Userid;
        if (attacker == null || !attacker.IsValid || attacker.IsBot || IsSamePlayer(attacker, victim))
            return;

        EnsurePlayer(attacker).Damage += Math.Max(0, @event.DmgHealth);
    }

    public void RecordBombPlanted(EventBombPlanted @event)
    {
        if (!IsTracking)
            return;

        var player = @event.Userid;
        if (player != null && player.IsValid && !player.IsBot)
            EnsurePlayer(player).Plants++;
    }

    public void RecordBombDefused(EventBombDefused @event)
    {
        if (!IsTracking)
            return;

        var player = @event.Userid;
        if (player != null && player.IsValid && !player.IsBot)
            EnsurePlayer(player).Defuses++;
    }

    public void RecordRoundEnd(EventRoundEnd @event)
    {
        if (!IsTracking || _currentMatch == null)
            return;

        var winner = (CsTeam)@event.Winner;
        if (winner != CsTeam.CounterTerrorist && winner != CsTeam.Terrorist)
            return;

        _currentMatch.RoundsPlayed++;
        var team1Won = Team1IsCurrently(winner);
        if (team1Won)
            _currentMatch.Team1Rounds++;
        else
            _currentMatch.Team2Rounds++;

        foreach (var player in _currentMatch.Players)
        {
            if (player.ApiTeam == "team1")
            {
                if (team1Won) player.RoundsWon++;
                else player.RoundsLost++;
            }
            else if (player.ApiTeam == "team2")
            {
                if (team1Won) player.RoundsLost++;
                else player.RoundsWon++;
            }
        }
    }

    public async Task FinishAndSendAsync()
    {
        if (!IsTracking || _currentMatch == null)
            return;

        var payload = _currentMatch;
        payload.EndedAt = DateTime.UtcNow;
        Reset();

        await _rankApiClient.SendMatchStatsAsync(payload);
    }

    public void Reset()
    {
        _currentMatch = null;
        _matchConfig = null;
    }

    private RankPlayerStatsPayload EnsurePlayer(CCSPlayerController player)
    {
        var steamId = player.SteamID.ToString();
        var apiTeam = GetApiTeam(steamId);
        var apiName = GetApiName(steamId);
        return EnsurePlayer(steamId, string.IsNullOrWhiteSpace(apiName) ? player.PlayerName : apiName, apiTeam);
    }

    private RankPlayerStatsPayload EnsurePlayer(string steamId, string name, string apiTeam)
    {
        if (_currentMatch == null)
            throw new InvalidOperationException("Rank match is not active.");

        var existing = _currentMatch.Players.FirstOrDefault(player => player.SteamId == steamId);
        if (existing != null)
        {
            if (!string.IsNullOrWhiteSpace(name))
                existing.Name = name;
            if (!string.IsNullOrWhiteSpace(apiTeam))
                existing.ApiTeam = apiTeam;
            return existing;
        }

        var stats = new RankPlayerStatsPayload
        {
            SteamId = steamId,
            Name = name,
            ApiTeam = apiTeam
        };

        _currentMatch.Players.Add(stats);
        return stats;
    }

    private string GetApiTeam(string steamId)
    {
        if (_matchConfig == null)
            return "unknown";

        if (_matchConfig.Team1.Players.ContainsKey(steamId))
            return "team1";

        if (_matchConfig.Team2.Players.ContainsKey(steamId))
            return "team2";

        return "unknown";
    }

    private string GetApiName(string steamId)
    {
        if (_matchConfig == null)
            return string.Empty;

        if (_matchConfig.Team1.Players.TryGetValue(steamId, out var team1Name))
            return team1Name;

        if (_matchConfig.Team2.Players.TryGetValue(steamId, out var team2Name))
            return team2Name;

        return string.Empty;
    }

    private bool Team1IsCurrently(CsTeam team)
    {
        if (_matchConfig != null)
        {
            var team1PlayersOnWinnerSide = 0;
            var team2PlayersOnWinnerSide = 0;

            foreach (var player in Utilities.GetPlayers().Where(player => player != null && player.IsValid && !player.IsBot && player.Team == team))
            {
                var steamId = player.SteamID.ToString();
                if (_matchConfig.Team1.Players.ContainsKey(steamId))
                    team1PlayersOnWinnerSide++;
                else if (_matchConfig.Team2.Players.ContainsKey(steamId))
                    team2PlayersOnWinnerSide++;
            }

            if (team1PlayersOnWinnerSide != team2PlayersOnWinnerSide)
                return team1PlayersOnWinnerSide > team2PlayersOnWinnerSide;
        }

        return _team1IsCT
            ? team == CsTeam.CounterTerrorist
            : team == CsTeam.Terrorist;
    }

    private static bool IsSamePlayer(CCSPlayerController? first, CCSPlayerController? second)
    {
        return first != null &&
               second != null &&
               first.IsValid &&
               second.IsValid &&
               first.SteamID == second.SteamID;
    }
}
