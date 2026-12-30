using System.Text.Json.Serialization;

namespace Brics.Models;

public class RankMatchPayload
{
    [JsonPropertyName("match_id")]
    public long MatchId { get; set; }

    [JsonPropertyName("map")]
    public string Map { get; set; } = string.Empty;

    [JsonPropertyName("team1_name")]
    public string Team1Name { get; set; } = string.Empty;

    [JsonPropertyName("team2_name")]
    public string Team2Name { get; set; } = string.Empty;

    [JsonPropertyName("team1_is_ct_start")]
    public bool Team1IsCtStart { get; set; }

    [JsonPropertyName("started_at")]
    public DateTime StartedAt { get; set; }

    [JsonPropertyName("ended_at")]
    public DateTime EndedAt { get; set; }

    [JsonPropertyName("rounds_played")]
    public int RoundsPlayed { get; set; }

    [JsonPropertyName("team1_rounds")]
    public int Team1Rounds { get; set; }

    [JsonPropertyName("team2_rounds")]
    public int Team2Rounds { get; set; }

    [JsonPropertyName("players")]
    public List<RankPlayerStatsPayload> Players { get; set; } = new();
}

public class RankPlayerStatsPayload
{
    [JsonPropertyName("steam_id")]
    public string SteamId { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("api_team")]
    public string ApiTeam { get; set; } = string.Empty;

    [JsonPropertyName("kills")]
    public int Kills { get; set; }

    [JsonPropertyName("deaths")]
    public int Deaths { get; set; }

    [JsonPropertyName("assists")]
    public int Assists { get; set; }

    [JsonPropertyName("headshots")]
    public int Headshots { get; set; }

    [JsonPropertyName("damage")]
    public int Damage { get; set; }

    [JsonPropertyName("plants")]
    public int Plants { get; set; }

    [JsonPropertyName("defuses")]
    public int Defuses { get; set; }

    [JsonPropertyName("rounds_won")]
    public int RoundsWon { get; set; }

    [JsonPropertyName("rounds_lost")]
    public int RoundsLost { get; set; }
}

/// <summary>
/// Fotografia imutavel e somente-leitura do estado atual da partida no RankStatsManager.
/// Nao altera a coleta nem aciona envio ou reset do ranking oficial.
/// </summary>
public sealed record RankMatchSnapshot(
    long MatchId,
    string Map,
    string Team1Name,
    string Team2Name,
    bool Team1IsCtStart,
    bool Team1IsCurrentlyCt,
    DateTime StartedAtUtc,
    int RoundsPlayed,
    int Team1Rounds,
    int Team2Rounds,
    IReadOnlyList<RankPlayerSnapshot> Players);

public sealed record RankPlayerSnapshot(
    string SteamId,
    string Name,
    string ApiTeam,
    int Kills,
    int Deaths,
    int Assists,
    int Headshots,
    int Damage,
    int Plants,
    int Defuses,
    int Mvps,
    int RoundsWon,
    int RoundsLost);
