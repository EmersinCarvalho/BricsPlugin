using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Brics.Models;

namespace Brics.Managers;

/// <summary>Durable outbox. Game callbacks only await local persistence, never HTTP.</summary>
public sealed class RoomCloseManager : IAsyncDisposable
{
    private readonly string _directory;
    private readonly Uri? _endpoint;
    private readonly HttpClient _client;
    private readonly string? _configurationError;
    public string? ConfigurationError => _configurationError;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly CancellationTokenSource _stop = new();
    private readonly Dictionary<RoomClosePayload, RoomCloseDelivery> _deliveries = new();
    private readonly Task _worker;
    private readonly Task _loaded;
    private volatile string _workerPhase = "STARTING";
    private volatile string? _workerError;
    private volatile RoomCloseDelivery? _activeDelivery;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public RoomCloseManager(string backendBaseUrl, string token, string directory,
        HttpMessageHandler? handler = null)
    {
        _directory = directory;
        _client = new HttpClient(handler ?? new HttpClientHandler { AllowAutoRedirect = false })
        {
            Timeout = TimeSpan.FromSeconds(10),
            MaxResponseContentBufferSize = 64 * 1024
        };
        _client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (!Uri.TryCreate(backendBaseUrl, UriKind.Absolute, out var baseUri) ||
            baseUri.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(baseUri.UserInfo))
            _configurationError = "HTTPS_BACKEND_REQUIRED";
        else if (string.IsNullOrWhiteSpace(token) || token.Any(char.IsWhiteSpace) || token.Any(char.IsControl))
            _configurationError = "ROOM_CLOSE_TOKEN_MISSING_OR_INVALID";
        else
        {
            _endpoint = new Uri(baseUri, "/sala/encerrar");
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        if (_configurationError != null)
            Console.WriteLine($"[Brics] [RoomClose] Envio pausado: {_configurationError}. Verifique RoomCloseApiToken em Cvars/BricsCvars.cs e a URL HTTPS do backend; recompile apos alterar Cvars e recarregue o plugin. Pendencias serao preservadas.");

        _loaded = Task.Run(() => LoadAsync(_stop.Token));
        _worker = Task.Run(() => RunAsync(_stop.Token));
    }

    // Read-only runtime diagnostics: never expose authorization headers or token values.
    public async Task<string> GetStatusAsync(RoomClosePayload? payload = null)
    {
        var header = $"[Brics] [RoomClose] build={GetType().Module.ModuleVersionId} " +
            $"UTC={DateTimeOffset.UtcNow:O} endpoint={_endpoint?.AbsoluteUri ?? "NAO_CONFIGURADO"} " +
            $"token={(_client.DefaultRequestHeaders.Authorization == null ? "NAO_CARREGADO" : "CONFIGURADO")} " +
            $"config={_configurationError ?? "OK"} emissor={_workerPhase} tarefa={_worker.Status} " +
            $"erro={_workerError ?? "-"} pasta={_directory}";
        if (!_loaded.IsCompletedSuccessfully)
            return header + $" fila={_loaded.Status} erro_leitura={_loaded.Exception?.GetBaseException().GetType().Name ?? "-"}";
        if (!await _gate.WaitAsync(TimeSpan.FromSeconds(1)))
            return header + " fila=OCUPADA_PERSISTINDO";
        try
        {
            var entries = payload != null
                ? _deliveries.Values.Where(d => d.Payload == payload).ToArray()
                : _deliveries.Values.Where(d => d.Status != "delivered").OrderBy(d => d.NextAttemptAt).Take(10).ToArray();
            header += $" pendentes={_deliveries.Values.Count(d => d.Status == "pending")} " +
                $"suspensas={_deliveries.Values.Count(d => d.Status == "suspended")}";
            if (entries.Length == 0)
                return header + (payload == null ? " sem_entregas_ativas" : $" matchid={payload.MatchId} servidor_id={payload.ServerId} NAO_ENCONTRADO");
            return header + Environment.NewLine + string.Join(Environment.NewLine, entries.Select(entry =>
            {
                var active = _activeDelivery;
                var d = active?.Payload == entry.Payload ? active : entry;
                return $"[Brics] [RoomClose] matchid={d.Payload.MatchId} servidor_id={d.Payload.ServerId} " +
                    $"estado={d.Status} tentativa={d.Attempts} HTTP={d.LastHttpStatus?.ToString() ?? "-"} " +
                    $"codigo={d.LastCode ?? "-"} proxima_UTC={d.NextAttemptAt:O}";
            }));
        }
        finally { _gate.Release(); }
    }

    // Returns only after an atomic, flushed local write. Duplicates (including delivered
    // receipts and suspended business errors) must not reset attempts or resume delivery.
    public async Task EnqueueAsync(RoomClosePayload payload)
    {
        if (!RoomClosePayload.IsValidId(payload.MatchId) || !RoomClosePayload.IsValidId(payload.ServerId))
            throw new ArgumentOutOfRangeException(nameof(payload));
        await _loaded;
        await _gate.WaitAsync(_stop.Token);
        try
        {
            if (_deliveries.TryGetValue(payload, out var existing))
            {
                Log(existing, _configurationError ?? "ALREADY_REGISTERED");
                return;
            }
            var delivery = new RoomCloseDelivery { Payload = payload, LastCode = _configurationError };
            await SaveAsync(delivery, _stop.Token);
            _deliveries.Add(payload, delivery);
            Log(delivery, _configurationError ?? "QUEUED");
        }
        finally { _gate.Release(); }
    }

    // Explicit operator action; never changes either ID or resends delivered receipts.
    public async Task<bool> ResumeAsync(RoomClosePayload payload)
    {
        await _loaded;
        await _gate.WaitAsync(_stop.Token);
        try
        {
            if (!_deliveries.TryGetValue(payload, out var delivery) || delivery.Status != "suspended")
                return false;
            delivery = delivery with { Status = "pending", NextAttemptAt = DateTimeOffset.UtcNow };
            await SaveAsync(delivery, _stop.Token);
            _deliveries[payload] = delivery;
            Log(delivery, "MANUAL_RESUME");
            return true;
        }
        finally { _gate.Release(); }
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_directory);
        foreach (var path in Directory.EnumerateFiles(_directory, "*.json"))
        {
            // Fail closed on an unreadable queue: never overwrite an unknown receipt.
            var delivery = JsonSerializer.Deserialize<RoomCloseDelivery>(await File.ReadAllTextAsync(path, cancellationToken));
            if (delivery?.Payload == null || !RoomClosePayload.IsValidId(delivery.Payload.MatchId) ||
                !RoomClosePayload.IsValidId(delivery.Payload.ServerId) || delivery.Attempts < 0 ||
                delivery.Status is not ("pending" or "suspended" or "delivered") ||
                !string.Equals(Path.GetFileName(path), FileName(delivery.Payload), StringComparison.Ordinal))
                throw new InvalidDataException("Invalid room close outbox entry.");
            if (_configurationError != null && delivery.Status == "pending" && delivery.Attempts == 0)
            {
                delivery = delivery with { LastCode = _configurationError };
                await SaveAsync(delivery, cancellationToken);
                Log(delivery, _configurationError);
            }
            _deliveries.Add(delivery.Payload, delivery);
        }
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            _workerPhase = "LOADING_OUTBOX";
            await _loaded;
            while (!cancellationToken.IsCancellationRequested)
            {
                _workerPhase = "SELECTING";
                RoomCloseDelivery? delivery;
                DateTimeOffset rateLimitUntil;
                await _gate.WaitAsync(cancellationToken);
                try
                {
                    // Recover the sender-wide rate limit after reload as well.
                    rateLimitUntil = _deliveries.Values
                        .Where(d => d.Status == "pending" && d.LastHttpStatus == 429)
                        .Select(d => d.NextAttemptAt).DefaultIfEmpty(DateTimeOffset.MinValue).Max();
                    delivery = _configurationError == null
                        ? _deliveries.Values.Where(d => d.Status == "pending" && d.NextAttemptAt <= DateTimeOffset.UtcNow)
                            .OrderBy(d => d.NextAttemptAt).FirstOrDefault()
                        : null;
                }
                finally { _gate.Release(); }

                if (rateLimitUntil > DateTimeOffset.UtcNow)
                {
                    _workerPhase = "WAITING_RETRY_AFTER";
                    await DelayUntilAsync(rateLimitUntil, cancellationToken);
                    continue;
                }

                if (delivery == null)
                {
                    _workerPhase = _configurationError == null ? "WAITING" : "CONFIG_BLOCKED";
                    await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
                    continue;
                }

                delivery = delivery with
                {
                    Attempts = delivery.Attempts == int.MaxValue ? int.MaxValue : delivery.Attempts + 1,
                    LastHttpStatus = null, LastCode = null
                };
                // Save the attempt before sending. A crash in flight simply retries the same IDs.
                _activeDelivery = delivery;
                _workerPhase = "PERSISTING_ATTEMPT";
                await SaveUntilSuccessfulAsync(delivery, cancellationToken);
                _workerPhase = "SENDING_HTTP";
                var result = await SendAsync(delivery, cancellationToken);
                // Do not repeat HTTP while unable to save a success or permanent error.
                _activeDelivery = result;
                _workerPhase = "PERSISTING_RESULT";
                await SaveUntilSuccessfulAsync(result, cancellationToken);
                await _gate.WaitAsync(cancellationToken);
                try { _deliveries[result.Payload] = result; }
                finally { _gate.Release(); }
                Log(result, result.LastCode ?? result.Status);
                _activeDelivery = null;

                // Rate limit is per IP, so pause this sender (not just this entry).
                if (result.LastHttpStatus == 429)
                {
                    var delay = result.NextAttemptAt - DateTimeOffset.UtcNow;
                    if (delay > TimeSpan.Zero)
                    {
                        _workerPhase = "WAITING_RETRY_AFTER";
                        await DelayUntilAsync(result.NextAttemptAt, cancellationToken);
                    }
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _workerPhase = "STOPPED";
        }
        catch (Exception ex)
        {
            _workerError = ex.GetType().Name;
            _workerPhase = "FAULTED";
            // Never print exception messages, remote bodies or headers (may contain secrets).
            Console.WriteLine($"[Brics] [RoomClose] Fila pausada: {ex.GetType().Name}. Verifique os arquivos locais e reinicie o plugin.");
        }
    }

    private async Task<RoomCloseDelivery> SendAsync(RoomCloseDelivery delivery, CancellationToken cancellationToken)
    {
        try
        {
            Log(delivery, "SENDING");
            using var response = await _client.PostAsJsonAsync(_endpoint, delivery.Payload, cancellationToken);
            var status = (int)response.StatusCode;
            delivery = delivery with { LastHttpStatus = status };
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (status == 200 && IsConfirmed(body, delivery.Payload))
                return delivery with { Status = "delivered", LastCode = "CONFIRMED" };
            if (status == 429)
            {
                var now = DateTimeOffset.UtcNow;
                var retryAt = response.Headers.RetryAfter?.Date ??
                    now.Add(response.Headers.RetryAfter?.Delta ?? Backoff(delivery.Attempts));
                return delivery with { NextAttemptAt = retryAt > now ? retryAt : now.AddSeconds(1), LastCode = "RATE_LIMITED" };
            }
            if (status >= 500 || status == 200)
                return Retry(delivery, status == 200 ? "INVALID_SUCCESS_RESPONSE" : ErrorCode(body, "SERVER_ERROR"));

            return delivery with { Status = "suspended", LastCode = ErrorCode(body, status == 401 ? "UNAUTHORIZED" : "UNEXPECTED_HTTP_STATUS") };
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Retry(delivery with { LastHttpStatus = null }, "TIMEOUT");
        }
        catch (HttpRequestException)
        {
            return Retry(delivery with { LastHttpStatus = null }, "NETWORK_ERROR");
        }
    }

    public static bool IsConfirmed(string body, RoomClosePayload expected)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            return root.ValueKind == JsonValueKind.Object &&
                root.TryGetProperty("success", out var success) && success.ValueKind == JsonValueKind.True &&
                root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object &&
                data.TryGetProperty("roomClosed", out var closed) && closed.ValueKind == JsonValueKind.True &&
                data.TryGetProperty("matchid", out var match) && match.ValueKind == JsonValueKind.Number &&
                match.TryGetInt64(out var matchId) && matchId == expected.MatchId &&
                data.TryGetProperty("servidor_id", out var server) && server.ValueKind == JsonValueKind.Number &&
                server.TryGetInt64(out var serverId) && serverId == expected.ServerId;
        }
        catch (JsonException) { return false; }
    }

    private static string ErrorCode(string body, string fallback)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.ValueKind == JsonValueKind.Object &&
                document.RootElement.TryGetProperty("code", out var code) && code.ValueKind == JsonValueKind.String)
                // Allowlist avoids logging a malicious/echoed token as an error code.
                return code.GetString() switch
                {
                    "INVALID_ROOM_CLOSE_INPUT" => "INVALID_ROOM_CLOSE_INPUT",
                    "ROOM_NOT_FOUND" => "ROOM_NOT_FOUND",
                    "ROOM_SERVER_MISMATCH" => "ROOM_SERVER_MISMATCH",
                    "ROOM_NOT_CANONICAL" => "ROOM_NOT_CANONICAL",
                    "ROOM_NOT_READY" => "ROOM_NOT_READY",
                    "ROOM_CLOSE_FAILED" => "ROOM_CLOSE_FAILED",
                    _ => fallback
                };
        }
        catch (JsonException) { }
        return fallback;
    }

    private static TimeSpan Backoff(int attempts)
    {
        var seconds = attempts switch { <= 1 => 2, 2 => 5, 3 => 15, 4 => 30, 5 => 60, 6 => 120, _ => 240 };
        return TimeSpan.FromSeconds(seconds * (1 + Random.Shared.NextDouble() * 0.25));
    }

    private static RoomCloseDelivery Retry(RoomCloseDelivery delivery, string code) =>
        delivery with { NextAttemptAt = DateTimeOffset.UtcNow.Add(Backoff(delivery.Attempts)), LastCode = code };

    private async Task SaveUntilSuccessfulAsync(RoomCloseDelivery delivery, CancellationToken cancellationToken)
    {
        while (true)
        {
            try { await SaveAsync(delivery, cancellationToken); _workerError = null; return; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _workerError = $"OUTBOX_WRITE_FAILED:{ex.GetType().Name}";
                Log(delivery, "OUTBOX_WRITE_FAILED");
                await Task.Delay(TimeSpan.FromSeconds(5), cancellationToken);
            }
        }
    }

    private static string FileName(RoomClosePayload payload) => $"{payload.ServerId}_{payload.MatchId}.json";

    private async Task SaveAsync(RoomCloseDelivery delivery, CancellationToken cancellationToken)
    {
        var path = Path.Combine(_directory, FileName(delivery.Payload));
        var temporary = path + ".tmp";
        await using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None,
            4096, FileOptions.Asynchronous | FileOptions.WriteThrough))
        {
            await JsonSerializer.SerializeAsync(stream, delivery, JsonOptions, cancellationToken);
            await stream.FlushAsync(cancellationToken);
        }
        File.Move(temporary, path, overwrite: true);
    }

    private static async Task DelayUntilAsync(DateTimeOffset until, CancellationToken cancellationToken)
    {
        while (true)
        {
            var remaining = until - DateTimeOffset.UtcNow;
            if (remaining <= TimeSpan.Zero)
                return;
            await Task.Delay(remaining > TimeSpan.FromMinutes(1) ? TimeSpan.FromMinutes(1) : remaining, cancellationToken);
        }
    }

    private static void Log(RoomCloseDelivery delivery, string code) => Console.WriteLine(
        $"[Brics] [RoomClose] matchid={delivery.Payload.MatchId} servidor_id={delivery.Payload.ServerId} " +
        $"tentativa={delivery.Attempts} HTTP={delivery.LastHttpStatus?.ToString() ?? "-"} codigo={code} estado={delivery.Status}");

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await _worker;
        _client.Dispose();
    }
}
