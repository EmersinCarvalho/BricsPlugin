using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Brics.Models;

namespace Brics.Managers;

public interface IMvpMusicApiClient
{
    /// <summary>
    /// Retorna null quando o jogador nao possui preferencia. Excecoes representam
    /// falha de comunicacao e devem preservar a entrada do cache.
    /// </summary>
    Task<MvpMusicPreference?> GetPreferenceAsync(string steamId, CancellationToken cancellationToken);
}

/// <summary>Cliente HTTP isolado da logica de jogo e de reproducao.</summary>
public sealed class MvpMusicApiClient : IMvpMusicApiClient, IDisposable
{
    private readonly string _endpointBase;
    private readonly bool _diagnosticLogs;
    private readonly HttpClient _httpClient;

    public MvpMusicApiClient(string backendBaseUrl, string apiToken, bool diagnosticLogs)
    {
        _endpointBase = $"{backendBaseUrl.TrimEnd('/')}/api/mvp-music/preferences";
        _diagnosticLogs = diagnosticLogs;
        _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        _httpClient.DefaultRequestHeaders.Add("User-Agent", "BricsPlugin/2.4.5");
        if (!string.IsNullOrWhiteSpace(apiToken))
            _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {apiToken}");
    }

    public async Task<MvpMusicPreference?> GetPreferenceAsync(string steamId, CancellationToken cancellationToken)
    {
        var url = $"{_endpointBase}/{Uri.EscapeDataString(steamId)}";
        using var response = await _httpClient.GetAsync(url, cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"MVP API respondeu {(int)response.StatusCode} ({response.StatusCode}).");

        var payload = await response.Content.ReadFromJsonAsync<MvpMusicPreferenceResponse>(cancellationToken: cancellationToken);
        if (payload == null || !payload.Success)
            throw new JsonException("Resposta MVP invalida: 'success' nao foi confirmado.");

        if (payload.Data != null && !string.Equals(payload.Data.SteamId, steamId, StringComparison.Ordinal))
            throw new JsonException("Resposta MVP invalida: SteamID nao corresponde a requisicao.");

        if (_diagnosticLogs)
            Console.WriteLine($"[Brics] [MVP] Preferencia recebida para SteamID={steamId}: {(payload.Data?.MusicId ?? "nenhuma")}");

        return payload.Data;
    }

    public void Dispose() => _httpClient.Dispose();
}
