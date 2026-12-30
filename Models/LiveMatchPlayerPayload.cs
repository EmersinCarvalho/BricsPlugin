using System.Text.Json.Serialization;

namespace Brics.Models;

/// <summary>
/// Estatistica individual de jogador enviada em POST /sala/live-state.
/// Campos alinhados ao validador parsePlayerStats do backend Dotrak.
/// </summary>
public sealed class LiveMatchPlayerPayload
{
    [JsonPropertyName("steamId")]
    public string SteamId { get; init; } = string.Empty;

    [JsonPropertyName("name")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; init; }

    [JsonPropertyName("apiTeam")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ApiTeam { get; init; }

    [JsonPropertyName("kills")]
    public int Kills { get; init; }

    [JsonPropertyName("deaths")]
    public int Deaths { get; init; }

    [JsonPropertyName("assists")]
    public int Assists { get; init; }

    [JsonPropertyName("headshots")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Headshots { get; init; }

    [JsonPropertyName("damage")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Damage { get; init; }

    [JsonPropertyName("plants")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Plants { get; init; }

    [JsonPropertyName("defuses")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Defuses { get; init; }

    [JsonPropertyName("roundsWon")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? RoundsWon { get; init; }

    [JsonPropertyName("roundsLost")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? RoundsLost { get; init; }

    [JsonPropertyName("mvps")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Mvps { get; init; }

    [JsonPropertyName("alive")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Alive { get; init; }
}
