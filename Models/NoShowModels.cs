using System.Text.Json.Serialization;

namespace Brics.Models;

public class NoShowMatchPayload
{
    [JsonPropertyName("match_id")]
    public int MatchId { get; set; }

    [JsonPropertyName("reason")]
    public string Reason { get; set; } = string.Empty;

    [JsonPropertyName("detected_at")]
    public DateTime DetectedAt { get; set; }

    [JsonPropertyName("players")]
    public List<NoShowPlayerPayload> Players { get; set; } = new();
}

public class NoShowPlayerPayload
{
    [JsonPropertyName("steam_id")]
    public string SteamId { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;
}
