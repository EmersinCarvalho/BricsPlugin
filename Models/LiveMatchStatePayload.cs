using System.Text.Json.Serialization;

namespace Brics.Models;

/// <summary>
/// Contrato HTTP de POST /sala/live-state do backend MixCS2.pt (dotrak).
/// </summary>
public sealed class LiveMatchStatePayload
{
    [JsonPropertyName("roomId")]
    public long RoomId { get; init; }

    [JsonPropertyName("serverId")]
    public long ServerId { get; init; }

    [JsonPropertyName("matchId")]
    public string MatchId { get; init; } = string.Empty;

    [JsonPropertyName("map")]
    public string? Map { get; init; }

    [JsonPropertyName("status")]
    public string Status { get; init; } = "waiting";

    [JsonPropertyName("round")]
    public int Round { get; init; }

    [JsonPropertyName("scoreSynced")]
    public bool ScoreSynced { get; init; }

    [JsonPropertyName("teamA")]
    public LiveMatchTeamPayload TeamA { get; init; } = new() { Id = "team-1" };

    [JsonPropertyName("teamB")]
    public LiveMatchTeamPayload TeamB { get; init; } = new() { Id = "team-2" };

    [JsonPropertyName("series")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public LiveMatchSeriesPayload? Series { get; init; }

    [JsonPropertyName("winnerTeam")]
    public string? WinnerTeam { get; init; }

    [JsonPropertyName("mvp")]
    public LiveMatchMvpPayload? Mvp { get; init; }

    [JsonPropertyName("playerStats")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<LiveMatchPlayerPayload>? PlayerStats { get; init; }

    [JsonPropertyName("sequence")]
    public long Sequence { get; init; }

    [JsonPropertyName("updatedAt")]
    public string UpdatedAt { get; init; } = string.Empty;
}

public sealed class LiveMatchSeriesPayload
{
    [JsonPropertyName("mapNumber")]
    public int MapNumber { get; init; }

    [JsonPropertyName("bestOf")]
    public int BestOf { get; init; }
}

public sealed class LiveMatchMvpPayload
{
    [JsonPropertyName("steamId")]
    public string SteamId { get; init; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; init; } = string.Empty;
}

public sealed record LiveMatchConfigOptions(
    bool Enabled,
    string ApiUrl,
    string ApiToken,
    int SyncIntervalSeconds = 30,
    int TimeoutSeconds = 5,
    int MaxRetries = 3,
    bool Debug = false);

public sealed record LiveMatchDeliveryResult(
    bool Succeeded,
    bool Ignored,
    bool Retryable,
    bool PermanentFailure,
    int? HttpStatus,
    string Code,
    TimeSpan? RetryAfter = null);
