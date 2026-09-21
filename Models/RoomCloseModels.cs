using System.Text.Json.Serialization;

namespace Brics.Models;

// Identity is copied at match load/end, never resolved from the current room during retry.
public sealed record RoomClosePayload(
    [property: JsonPropertyName("matchid")] long MatchId,
    [property: JsonPropertyName("servidor_id")] long ServerId)
{
    public const long MaxSafeInteger = 9007199254740991;
    public static bool IsValidId(long value) => value is > 0 and <= MaxSafeInteger;
    public static bool IsSingleMap(MatchApiResponse config) =>
        config.NumMaps == 1 && config.MapList is { Count: 1 } && !string.IsNullOrWhiteSpace(config.MapList[0]);

    public static RoomClosePayload? Capture(MixState? state) =>
        state?.IsStarted == true ? CaptureLoaded(state) : null;

    // Explicit admin test can run after the API has loaded the room, before live starts.
    public static RoomClosePayload? CaptureLoaded(MixState? state) =>
        state is { Configuration: not null } &&
        IsSingleMap(state.Configuration) && state.MatchId == state.Configuration.MatchId &&
        IsValidId(state.MatchId) && IsValidId(state.ServerId)
            ? new(state.MatchId, state.ServerId) : null;
}

public sealed record RoomCloseDelivery
{
    public required RoomClosePayload Payload { get; init; }
    public string Status { get; init; } = "pending";
    public int Attempts { get; init; }
    public DateTimeOffset NextAttemptAt { get; init; } = DateTimeOffset.UtcNow;
    public int? LastHttpStatus { get; init; }
    public string? LastCode { get; init; }
}
