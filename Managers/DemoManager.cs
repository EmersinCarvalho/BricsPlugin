using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Brics.Models;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;

namespace Brics.Managers;

public class DemoManager : IDemoManager
{
    private readonly BasePlugin _plugin;
    private readonly BricsConfig _config;
    private readonly HttpClient _httpClient;
    private string? _currentMatchId;
    private string? _currentMapName;

    public bool IsRecording { get; private set; }
    public string? CurrentDemoName { get; private set; }

    public DemoManager(BasePlugin plugin, BricsConfig config)
    {
        _plugin = plugin;
        _config = config;
        _httpClient = new HttpClient();
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("BricsPlugin/2.4.0");
        _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    public void StartDemo(MatchApiResponse matchConfig)
    {
        ArgumentNullException.ThrowIfNull(matchConfig);

        StartDemo(
            matchConfig.MatchId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            matchConfig.MapList.FirstOrDefault(),
            matchConfig.Team1.Name,
            matchConfig.Team2.Name);
    }

    public void StartDemo(string? matchId = null, string? mapName = null)
    {
        StartDemo(matchId, mapName, null, null);
    }

    private void StartDemo(string? matchId, string? mapName, string? team1Name, string? team2Name)
    {
        if (!_config.DemoEnabled)
        {
            Console.WriteLine("[Brics] [Demo] Gravacao ignorada: demo_enabled esta desativado");
            return;
        }

        if (IsRecording)
        {
            Console.WriteLine($"[Brics] [Demo] Ja existe uma demo em gravacao: {CurrentDemoName}");
            return;
        }

        try
        {
            _currentMatchId = string.IsNullOrWhiteSpace(matchId) ? null : matchId;
            _currentMapName = string.IsNullOrWhiteSpace(mapName) ? "unknown" : mapName;
            CurrentDemoName = BuildDemoName(_currentMatchId, _currentMapName, team1Name, team2Name);

            Server.ExecuteCommand("tv_enable 1");
            Server.ExecuteCommand($"tv_record \"{CurrentDemoName}\"");

            IsRecording = true;
            Console.WriteLine($"[Brics] [Demo] Gravacao iniciada: {CurrentDemoName}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Brics] [Demo] Erro ao iniciar gravacao: {ex.Message}");
            CurrentDemoName = null;
            _currentMatchId = null;
            _currentMapName = null;
            IsRecording = false;
        }
    }

    public void StopDemo()
    {
        if (!IsRecording)
            return;

        var demoName = CurrentDemoName;
        var matchId = _currentMatchId;
        var mapName = _currentMapName;

        try
        {
            Server.ExecuteCommand("tv_stoprecord");
            Console.WriteLine($"[Brics] [Demo] Gravacao parada: {demoName}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Brics] [Demo] Erro ao parar gravacao: {ex.Message}");
        }
        finally
        {
            IsRecording = false;
            CurrentDemoName = null;
            _currentMatchId = null;
            _currentMapName = null;
        }

        if (!string.IsNullOrWhiteSpace(demoName) && !string.IsNullOrWhiteSpace(_config.DemoApiUrl))
            _ = SendDemoToApiAsync(demoName, matchId, mapName);
    }

    private static string BuildDemoName(
        string? matchId,
        string? mapName,
        string? team1Name,
        string? team2Name)
    {
        var safeMatchId = SanitizeNamePart(matchId ?? "unknown");
        if (string.IsNullOrWhiteSpace(safeMatchId))
            safeMatchId = "unknown";

        var safeMap = SanitizeNamePart(mapName ?? "unknown");
        if (string.IsNullOrWhiteSpace(safeMap))
            safeMap = "unknown";

        var safeTeam1 = SanitizeNamePart(team1Name ?? string.Empty);
        var safeTeam2 = SanitizeNamePart(team2Name ?? string.Empty);

        var teams = !string.IsNullOrWhiteSpace(safeTeam1) && !string.IsNullOrWhiteSpace(safeTeam2)
            ? $"-{safeTeam1}vs{safeTeam2}"
            : string.Empty;

        return $"Id-{safeMatchId}-{safeMap}{teams}.dem";
    }

    private static string SanitizeNamePart(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var sanitized = Regex.Replace(value.Trim(), "\\s+", " ");
        sanitized = Regex.Replace(sanitized, "[<>:\"/\\\\|?*;]", string.Empty);
        sanitized = Regex.Replace(sanitized, "[\\p{Cc}\\p{Cf}]", string.Empty);

        while (sanitized.Contains("..", StringComparison.Ordinal))
            sanitized = sanitized.Replace("..", ".", StringComparison.Ordinal);

        return sanitized.Trim(' ', '.', '-', '_');
    }

    private async Task SendDemoToApiAsync(string demoName, string? matchId, string? mapName)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, _config.DemoApiUrl);

            if (!string.IsNullOrWhiteSpace(_config.DemoApiToken))
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _config.DemoApiToken);

            var payload = new DemoApiPayload
            {
                DemoName = demoName,
                MatchId = matchId ?? string.Empty,
                Map = mapName ?? string.Empty,
                Status = "disponivel"
            };

            var json = JsonSerializer.Serialize(payload);
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.SendAsync(request);
            var responseBody = await response.Content.ReadAsStringAsync();

            if (response.IsSuccessStatusCode)
            {
                Console.WriteLine($"[Brics] [Demo] Dados enviados para API: {demoName}");
                return;
            }

            Console.WriteLine($"[Brics] [Demo] Erro HTTP {response.StatusCode} ao enviar demo para API: {responseBody}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Brics] [Demo] Erro ao enviar demo para API: {ex.Message}");
        }
    }

    private sealed class DemoApiPayload
    {
        [JsonPropertyName("demo_name")]
        public string DemoName { get; set; } = string.Empty;

        [JsonPropertyName("match_id")]
        public string MatchId { get; set; } = string.Empty;

        [JsonPropertyName("map")]
        public string Map { get; set; } = string.Empty;

        [JsonPropertyName("status")]
        public string Status { get; set; } = string.Empty;
    }
}
