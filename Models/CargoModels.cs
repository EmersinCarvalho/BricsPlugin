using System.Text.Json.Serialization;

namespace Brics.Models;

/// <summary>
/// Modelo de resposta da API de cargos
/// </summary>
public class CargoApiResponse
{
    [JsonPropertyName("success")]
    public bool Success { get; set; }

    [JsonPropertyName("count")]
    public int Count { get; set; }

    [JsonPropertyName("data")]
    public List<CargoData> Data { get; set; } = new List<CargoData>();
}

/// <summary>
/// Dados individuais de cada jogador
/// </summary>
public class CargoData
{
    [JsonPropertyName("steamid")]
    public string SteamId { get; set; } = string.Empty;

    [JsonPropertyName("cargo_id")]
    public int CargoId { get; set; }
}

/// <summary>
/// Enum com os cargos disponíveis
/// </summary>
public enum Cargo
{
    MEMBRO = 1,
    VIP = 2,
    ADM = 3,
    ADM_E_VIP = 4,
    MASTER = 5,
    CEO = 6
}
