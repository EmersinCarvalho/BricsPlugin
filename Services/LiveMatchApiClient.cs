using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Brics.Models;

namespace Brics.Services;

public interface ILiveMatchApiClient : IDisposable
{
    string? ConfigurationError { get; }
    string EndpointDisplay { get; }
    Task<LiveMatchDeliveryResult> SendAsync(LiveMatchStatePayload payload, CancellationToken cancellationToken);
    void SaveFinalFallback(LiveMatchStatePayload payload, string reason);
}

/// <summary>
/// Cliente HTTP dedicado para POST /sala/live-state.
/// Reutiliza uma unica instancia de HttpClient, valida HTTPS (exceto loopback em testes locais)
/// e nunca expoe credenciais em logs ou mensagens de erro.
/// </summary>
public sealed class LiveMatchApiClient : ILiveMatchApiClient
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = null,
        WriteIndented = false
    };

    private static readonly JsonSerializerOptions IndentedOptions = new()
    {
        WriteIndented = true
    };

    private static readonly HashSet<string> AllowedErrorCodes = new(StringComparer.Ordinal)
    {
        "INVALID_LIVE_STATE_INPUT",
        "ROOM_NOT_FOUND",
        "ROOM_SERVER_MISMATCH",
        "ROOM_NOT_CANONICAL",
        "MAP_NOT_SELECTED",
        "PAYLOAD_TOO_LARGE",
        "LIVE_STATE_FAILED"
    };

    private readonly Uri? _endpoint;
    private readonly string _fallbackDirectory;
    private readonly HttpClient _httpClient;
    private readonly bool _debug;

    public string? ConfigurationError { get; }
    public string EndpointDisplay => _endpoint?.AbsoluteUri ?? "NAO_CONFIGURADO";

    public LiveMatchApiClient(
        LiveMatchConfigOptions options,
        string fallbackDirectory,
        HttpMessageHandler? handler = null)
    {
        _fallbackDirectory = fallbackDirectory;
        _debug = options.Debug;

        var timeoutSeconds = Math.Clamp(options.TimeoutSeconds, 1, 30);
        _httpClient = new HttpClient(handler ?? new HttpClientHandler { AllowAutoRedirect = false })
        {
            Timeout = TimeSpan.FromSeconds(timeoutSeconds),
            MaxResponseContentBufferSize = 64 * 1024
        };
        _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        _httpClient.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "BricsPlugin/2.4.10");

        if (!Uri.TryCreate(options.ApiUrl?.Trim(), UriKind.Absolute, out var endpointUri) ||
            !string.IsNullOrEmpty(endpointUri.UserInfo) ||
            !IsAllowedScheme(endpointUri))
        {
            ConfigurationError = "LIVE_STATE_URL_INVALID_OR_INSECURE";
            return;
        }

        var token = options.ApiToken;
        if (string.IsNullOrWhiteSpace(token) || token.Any(char.IsWhiteSpace) || token.Any(char.IsControl))
        {
            ConfigurationError = "LIVE_STATE_TOKEN_MISSING_OR_INVALID";
            return;
        }

        _endpoint = endpointUri;
        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    public async Task<LiveMatchDeliveryResult> SendAsync(LiveMatchStatePayload payload, CancellationToken cancellationToken)
    {
        if (ConfigurationError != null || _endpoint == null)
        {
            return new LiveMatchDeliveryResult(
                Succeeded: false,
                Ignored: false,
                Retryable: false,
                PermanentFailure: true,
                HttpStatus: null,
                Code: ConfigurationError ?? "NOT_CONFIGURED");
        }

        try
        {
            var json = JsonSerializer.Serialize(payload, SerializerOptions);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var response = await _httpClient.PostAsync(_endpoint, content, cancellationToken).ConfigureAwait(false);
            var statusCode = (int)response.StatusCode;
            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

            if (statusCode == 200)
                return ParseSuccessResponse(body);

            if (statusCode == 429)
            {
                var retryAfter = ParseRetryAfter(response.Headers.RetryAfter);
                return new LiveMatchDeliveryResult(
                    Succeeded: false,
                    Ignored: false,
                    Retryable: true,
                    PermanentFailure: false,
                    HttpStatus: 429,
                    Code: "RATE_LIMITED",
                    RetryAfter: retryAfter);
            }

            if (statusCode >= 500)
            {
                return new LiveMatchDeliveryResult(
                    Succeeded: false,
                    Ignored: false,
                    Retryable: true,
                    PermanentFailure: false,
                    HttpStatus: statusCode,
                    Code: ExtractSafeErrorCode(body, "SERVER_ERROR"));
            }

            if (statusCode is 401 or 403)
            {
                return new LiveMatchDeliveryResult(
                    Succeeded: false,
                    Ignored: false,
                    Retryable: false,
                    PermanentFailure: true,
                    HttpStatus: statusCode,
                    Code: "UNAUTHORIZED");
            }

            return new LiveMatchDeliveryResult(
                Succeeded: false,
                Ignored: false,
                Retryable: false,
                PermanentFailure: true,
                HttpStatus: statusCode,
                Code: ExtractSafeErrorCode(body, "CLIENT_ERROR"));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new LiveMatchDeliveryResult(
                Succeeded: false,
                Ignored: false,
                Retryable: true,
                PermanentFailure: false,
                HttpStatus: null,
                Code: "TIMEOUT");
        }
        catch (HttpRequestException)
        {
            return new LiveMatchDeliveryResult(
                Succeeded: false,
                Ignored: false,
                Retryable: true,
                PermanentFailure: false,
                HttpStatus: null,
                Code: "NETWORK_ERROR");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (_debug)
                Console.WriteLine($"[BRICS] [LIVE STATE] Erro inesperado ao enviar snapshot: {ex.GetType().Name}");

            return new LiveMatchDeliveryResult(
                Succeeded: false,
                Ignored: false,
                Retryable: false,
                PermanentFailure: true,
                HttpStatus: null,
                Code: $"UNEXPECTED_{ex.GetType().Name}");
        }
    }

    public void SaveFinalFallback(LiveMatchStatePayload payload, string reason)
    {
        try
        {
            Directory.CreateDirectory(_fallbackDirectory);
            var safeReason = SanitizeFileToken(reason);
            var safeMatchId = SanitizeFileToken(payload.MatchId);
            var fileName = $"live_match_{safeMatchId}_{DateTime.UtcNow:yyyyMMdd_HHmmss}_{safeReason}.json";
            var path = Path.Combine(_fallbackDirectory, fileName);
            var json = JsonSerializer.Serialize(payload, IndentedOptions);
            File.WriteAllText(path, json, Encoding.UTF8);
            Console.WriteLine($"[BRICS] [LIVE STATE] Estado final salvo para recuperacao: {path}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[BRICS] [LIVE STATE] Falha ao salvar fallback do estado final: {ex.GetType().Name}");
        }
    }

    private static LiveMatchDeliveryResult ParseSuccessResponse(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Object &&
                root.TryGetProperty("success", out var success) &&
                success.ValueKind == JsonValueKind.True)
            {
                if (root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object)
                {
                    var ignored = data.TryGetProperty("ignored", out var ignoredProp) && ignoredProp.ValueKind == JsonValueKind.True;
                    if (ignored)
                    {
                        var reason = data.TryGetProperty("reason", out var reasonProp) && reasonProp.ValueKind == JsonValueKind.String
                            ? reasonProp.GetString() ?? "IGNORED"
                            : "IGNORED";
                        return new LiveMatchDeliveryResult(true, true, false, false, 200, reason);
                    }
                }

                return new LiveMatchDeliveryResult(true, false, false, false, 200, "APPLIED");
            }
        }
        catch (JsonException)
        {
            // Se a resposta 200 nao seguir o envelope JSON esperado, trata como erro transitorio.
        }

        return new LiveMatchDeliveryResult(false, false, true, false, 200, "INVALID_SUCCESS_RESPONSE");
    }

    private static TimeSpan? ParseRetryAfter(RetryConditionHeaderValue? header)
    {
        if (header == null)
            return null;

        if (header.Delta is { } delta && delta > TimeSpan.Zero)
            return delta > TimeSpan.FromMinutes(2) ? TimeSpan.FromMinutes(2) : delta;

        if (header.Date is { } date)
        {
            var wait = date - DateTimeOffset.UtcNow;
            if (wait > TimeSpan.Zero)
                return wait > TimeSpan.FromMinutes(2) ? TimeSpan.FromMinutes(2) : wait;
        }

        return null;
    }

    private static string ExtractSafeErrorCode(string body, string fallback)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.ValueKind == JsonValueKind.Object &&
                document.RootElement.TryGetProperty("code", out var codeProp) &&
                codeProp.ValueKind == JsonValueKind.String)
            {
                var candidate = codeProp.GetString();
                if (candidate != null && AllowedErrorCodes.Contains(candidate))
                    return candidate;
            }
        }
        catch (JsonException)
        {
        }

        return fallback;
    }

    private static bool IsAllowedScheme(Uri uri)
    {
        if (uri.Scheme == Uri.UriSchemeHttps)
            return true;

        // HTTP permitido apenas em loopback para testes locais isolados.
        return uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback;
    }

    private static string SanitizeFileToken(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return "unknown";

        var sb = new StringBuilder(raw.Length);
        foreach (var ch in raw)
        {
            if (char.IsLetterOrDigit(ch) || ch is '_' or '-')
                sb.Append(ch);
        }

        return sb.Length == 0 ? "unknown" : sb.ToString();
    }

    public void Dispose()
    {
        _httpClient.Dispose();
    }
}
