using System.Net.Http.Json;
using System.Text.Json;
using Brics.Models;

namespace Brics.Managers;

public interface IRankApiClient
{
    Task SendMatchStatsAsync(RankMatchPayload payload);
}

public class RankApiClient : IRankApiClient
{
    private readonly string _apiUrl;
    private readonly string _apiToken;
    private readonly string _fallbackDirectory;
    private readonly HttpClient _httpClient = new();

    public RankApiClient(string apiUrl, string apiToken, string fallbackDirectory)
    {
        _apiUrl = apiUrl;
        _apiToken = apiToken;
        _fallbackDirectory = fallbackDirectory;
        _httpClient.DefaultRequestHeaders.Add("User-Agent", "BricsPlugin/2.4.0");

        if (!string.IsNullOrWhiteSpace(_apiToken))
            _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {_apiToken}");
    }

    public async Task SendMatchStatsAsync(RankMatchPayload payload)
    {
        if (string.IsNullOrWhiteSpace(_apiUrl))
        {
            SaveFallback(payload, "rank_api_url_nao_configurada");
            return;
        }

        try
        {
            var response = await _httpClient.PostAsJsonAsync(_apiUrl, payload);
            if (response.IsSuccessStatusCode)
            {
                Console.WriteLine($"[Brics] [Ranks] Estatisticas enviadas para API. MatchId={payload.MatchId}");
                return;
            }

            var body = await response.Content.ReadAsStringAsync();
            Console.WriteLine($"[Brics] [Ranks] Erro HTTP ao enviar estatisticas: {(int)response.StatusCode} {response.StatusCode} | {body}");
            SaveFallback(payload, $"http_{(int)response.StatusCode}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Brics] [Ranks] Erro ao enviar estatisticas: {ex.Message}");
            SaveFallback(payload, "exception");
        }
    }

    private void SaveFallback(RankMatchPayload payload, string reason)
    {
        try
        {
            Directory.CreateDirectory(_fallbackDirectory);
            var fileName = $"rank_match_{payload.MatchId}_{DateTime.Now:yyyyMMdd_HHmmss}_{reason}.json";
            var path = Path.Combine(_fallbackDirectory, fileName);
            var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(path, json);
            Console.WriteLine($"[Brics] [Ranks] Payload salvo para reenvio manual: {path}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Brics] [Ranks] Erro ao salvar fallback de estatisticas: {ex.Message}");
        }
    }
}
