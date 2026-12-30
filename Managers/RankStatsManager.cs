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
    void RecordRoundMvp(EventRoundMvp @event);
    RankMatchSnapshot? GetCurrentSnapshot();
    bool TryReconcileRoundRestore(int team1Rounds, int team2Rounds);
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
    private readonly Dictionary<string, int> _playerMvps = new(StringComparer.Ordinal);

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
        _playerMvps.Clear();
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

        var team1Won = Team1IsCurrently(winner);
        _currentMatch.RoundsPlayed++;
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

    public void RecordRoundMvp(EventRoundMvp @event)
    {
        if (!IsTracking)
            return;

        var player = @event.Userid;
        if (player == null || !player.IsValid || player.IsBot)
            return;

        var steamId = player.SteamID.ToString();
        if (string.IsNullOrWhiteSpace(steamId))
            return;

        _playerMvps[steamId] = _playerMvps.TryGetValue(steamId, out var count) ? count + 1 : 1;
    }

    public RankMatchSnapshot? GetCurrentSnapshot()
    {
        if (!IsTracking || _currentMatch == null)
            return null;

        var team1IsCurrentlyCt = Team1IsCurrently(CsTeam.CounterTerrorist);
        var players = new List<RankPlayerSnapshot>(_currentMatch.Players.Count);
        foreach (var p in _currentMatch.Players)
        {
            _playerMvps.TryGetValue(p.SteamId, out var mvps);
            players.Add(new RankPlayerSnapshot(
                SteamId: p.SteamId,
                Name: p.Name,
                ApiTeam: p.ApiTeam,
                Kills: p.Kills,
                Deaths: p.Deaths,
                Assists: p.Assists,
                Headshots: p.Headshots,
                Damage: p.Damage,
                Plants: p.Plants,
                Defuses: p.Defuses,
                Mvps: mvps,
                RoundsWon: p.RoundsWon,
                RoundsLost: p.RoundsLost));
        }

        return new RankMatchSnapshot(
            MatchId: _currentMatch.MatchId,
            Map: _currentMatch.Map,
            Team1Name: _currentMatch.Team1Name,
            Team2Name: _currentMatch.Team2Name,
            Team1IsCtStart: _currentMatch.Team1IsCtStart,
            Team1IsCurrentlyCt: team1IsCurrentlyCt,
            StartedAtUtc: _currentMatch.StartedAt,
            RoundsPlayed: _currentMatch.RoundsPlayed,
            Team1Rounds: _currentMatch.Team1Rounds,
            Team2Rounds: _currentMatch.Team2Rounds,
            Players: players);
    }

    public bool TryReconcileRoundRestore(int team1Rounds, int team2Rounds)
    {
        if (!IsTracking || _currentMatch == null)
            return false;

        if (team1Rounds < 0 || team2Rounds < 0)
            return false;

        var newTotal = team1Rounds + team2Rounds;
        if (newTotal >= _currentMatch.RoundsPlayed)
            return false;

        _currentMatch.Team1Rounds = team1Rounds;
        _currentMatch.Team2Rounds = team2Rounds;
        _currentMatch.RoundsPlayed = newTotal;

        foreach (var player in _currentMatch.Players)
        {
            if (player.ApiTeam == "team1")
            {
                player.RoundsWon = team1Rounds;
                player.RoundsLost = team2Rounds;
            }
            else if (player.ApiTeam == "team2")
            {
                player.RoundsWon = team2Rounds;
                player.RoundsLost = team1Rounds;
            }
        }

        return true;
    }

    public void Reset()
    {
        _currentMatch = null;
        _matchConfig = null;
        _playerMvps.Clear();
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

    public static bool ResolveTeam1IsCurrentlyCt(
        MatchApiResponse? matchConfig,
        bool team1IsCtStart,
        int roundsPlayed,
        int maxRounds,
        int overtimeMaxRounds,
        IReadOnlyCollection<(string SteamId, CsTeam Team)> activePlayers)
    {
        if (matchConfig != null && activePlayers.Count > 0)
        {
            var votesTeam1IsCt = 0;
            var votesTeam1IsT = 0;

            foreach (var (steamId, side) in activePlayers)
            {
                if (side != CsTeam.CounterTerrorist && side != CsTeam.Terrorist)
                    continue;

                if (matchConfig.Team1.Players.ContainsKey(steamId))
                {
                    if (side == CsTeam.CounterTerrorist) votesTeam1IsCt++;
                    else votesTeam1IsT++;
                }
                else if (matchConfig.Team2.Players.ContainsKey(steamId))
                {
                    if (side == CsTeam.Terrorist) votesTeam1IsCt++;
                    else votesTeam1IsT++;
                }
            }

            if (votesTeam1IsCt != votesTeam1IsT)
                return votesTeam1IsCt > votesTeam1IsT;
        }

        if (maxRounds >= 2)
        {
            var half = Math.Max(1, maxRounds / 2);
            if (roundsPlayed < half)
                return team1IsCtStart;
            if (roundsPlayed < maxRounds)
                return !team1IsCtStart;

            var otHalf = Math.Max(1, overtimeMaxRounds / 2);
            var otRounds = roundsPlayed - maxRounds;
            var otHalfIndex = otRounds / otHalf;
            var flips = (otHalfIndex + 1) / 2;
            return flips % 2 == 0 ? !team1IsCtStart : team1IsCtStart;
        }

        return team1IsCtStart;
    }

    private bool Team1IsCurrently(CsTeam team)
    {
        var active = new List<(string SteamId, CsTeam Team)>();
        try
        {
            foreach (var player in Utilities.GetPlayers())
            {
                if (player == null || !player.IsValid || player.IsBot)
                    continue;
                active.Add((player.SteamID.ToString(), player.Team));
            }
        }
        catch
        {
        }

        var team1IsCt = ResolveTeam1IsCurrentlyCt(
            _matchConfig,
            _team1IsCT,
            _currentMatch?.RoundsPlayed ?? 0,
            maxRounds: 24,
            overtimeMaxRounds: 6,
            active);

        return team1IsCt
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
