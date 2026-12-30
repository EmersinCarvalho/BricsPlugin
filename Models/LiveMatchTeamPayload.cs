using System.Text.Json.Serialization;

namespace Brics.Models;

/// <summary>
/// Payload de equipa enviado em POST /sala/live-state.
/// A identidade da equipa (team-1 / team-2) permanece fixa durante toda a partida;
/// apenas Side alterna entre "CT" e "TR" nas trocas de lado.
/// </summary>
public sealed class LiveMatchTeamPayload
{
    [JsonPropertyName("id")]
    public string Id { get; init; } = string.Empty;

    [JsonPropertyName("name")]
    public string? Name { get; init; }

    [JsonPropertyName("score")]
    public int? Score { get; init; }

    [JsonPropertyName("side")]
    public string? Side { get; init; }
}
