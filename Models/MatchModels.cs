using System.Text.Json.Serialization;

namespace Brics.Models;

/// <summary>
/// Modelo de resposta da API de partidas
/// </summary>
public class MatchApiResponse
{
    [JsonPropertyName("matchid")]
    public long MatchId { get; set; }

    [JsonPropertyName("team1")]
    public TeamData Team1 { get; set; } = new TeamData();

    [JsonPropertyName("team2")]
    public TeamData Team2 { get; set; } = new TeamData();

    [JsonPropertyName("num_maps")]
    public int NumMaps { get; set; }

    [JsonPropertyName("maplist")]
    public List<string> MapList { get; set; } = new List<string>();

    [JsonPropertyName("map_sides")]
    public List<string> MapSides { get; set; } = new List<string>();

    [JsonPropertyName("spectators")]
    public SpectatorData Spectators { get; set; } = new SpectatorData();

    [JsonPropertyName("clinch_series")]
    public bool ClinchSeries { get; set; }

    [JsonPropertyName("players_per_team")]
    public int PlayersPerTeam { get; set; }

    [JsonPropertyName("cvars")]
    public Dictionary<string, string> Cvars { get; set; } = new Dictionary<string, string>();
}

/// <summary>
/// Dados de uma equipe
/// </summary>
public class TeamData
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("players")]
    public Dictionary<string, string> Players { get; set; } = new Dictionary<string, string>();
}

/// <summary>
/// Dados de espectadores
/// </summary>
public class SpectatorData
{
    [JsonPropertyName("players")]
    public Dictionary<string, string> Players { get; set; } = new Dictionary<string, string>();
}

/// <summary>
/// Estado da partida MIX em andamento
/// </summary>
public class MixState
{
    public long MatchId { get; init; }
    public long ServerId { get; init; }
    public MatchApiResponse? Configuration { get; set; }
    public HashSet<string> PlayersReady { get; set; } = new HashSet<string>();
    public bool IsStarted { get; set; }
    public bool HasChangedToMatchMap { get; set; }
    public DateTime CreatedAt { get; set; }
}
