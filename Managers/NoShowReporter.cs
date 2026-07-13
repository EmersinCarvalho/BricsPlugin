using System.Net.Http.Json;
using System.Text.Json;
using Brics.Models;

namespace Brics.Managers;

public interface INoShowReporter
{
    Task ReportAsync(NoShowMatchPayload payload);
}

public class NoShowReporter : INoShowReporter
{
    private readonly bool _enabled;
    private readonly string _apiUrl;
    private readonly string _fallbackDirectory;
    private readonly HttpClient _httpClient = new();

    public NoShowReporter(bool enabled, string apiUrl, string apiToken, string fallbackDirectory)
    {
        _enabled = enabled;
        _apiUrl = apiUrl;
        _fallbackDirectory = fallbackDirectory;
        _httpClient.Timeout = TimeSpan.FromSeconds(10);
        _httpClient.DefaultRequestHeaders.Add("User-Agent", "BricsPlugin/2.4.0");

        if (!string.IsNullOrWhiteSpace(apiToken))
            _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {apiToken}");
    }

    public async Task ReportAsync(NoShowMatchPayload payload)
    {
        if (!_enabled || payload.Players.Count == 0)
            return;

        if (string.IsNullOrWhiteSpace(_apiUrl))
        {
            SaveFallback(payload, "no_show_api_url_nao_configurada");
            return;
        }

        try
        {
            var response = await _httpClient.PostAsJsonAsync(_apiUrl, payload);
            if (response.IsSuccessStatusCode)
            {
                Console.WriteLine($"[Brics] [NoShow] {payload.Players.Count} faltoso(s) enviado(s). MatchId={payload.MatchId}");
                return;
            }

            var body = await response.Content.ReadAsStringAsync();
            Console.WriteLine($"[Brics] [NoShow] Erro HTTP: {(int)response.StatusCode} {response.StatusCode} | {body}");
            SaveFallback(payload, $"http_{(int)response.StatusCode}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Brics] [NoShow] Erro ao enviar faltosos: {ex.Message}");
            SaveFallback(payload, "exception");
        }
    }

    private void SaveFallback(NoShowMatchPayload payload, string reason)
    {
        try
        {
            Directory.CreateDirectory(_fallbackDirectory);
            var fileName = $"no_show_match_{payload.MatchId}_{DateTime.Now:yyyyMMdd_HHmmss_fff}_{reason}.json";
            var path = Path.Combine(_fallbackDirectory, fileName);
            var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(path, json);
            Console.WriteLine($"[Brics] [NoShow] Payload salvo para reenvio manual: {path}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Brics] [NoShow] Erro ao salvar fallback: {ex.Message}");
        }
    }
}
