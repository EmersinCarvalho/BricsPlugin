using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using Brics.Models;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;

namespace Brics.Managers;

public class DemoManager : IDemoManager
{
    private const int MaxSourceTvAttempts = 20;
    private const int MaxFileConfirmationAttempts = 40;
    private const int MaxFinalizationAttempts = 20;
    private const int MaxUploadAttempts = 3;
    private const int MinimumUploadTimeoutSeconds = 90;
    private const int MaximumUploadTimeoutSeconds = 1800;
    private const float RetrySeconds = 0.25f;

    private readonly BasePlugin _plugin;
    private readonly BricsConfig _config;
    private readonly HttpClient _httpClient;
    private DemoRecordingContext? _currentContext;
    private bool _recordCommandSent;
    private int _startGeneration;
    private int _uploadsInProgress;

    public bool IsStarting { get; private set; }
    public bool IsRecording { get; private set; }
    public bool IsFinalizing { get; private set; }
    public bool IsUploading => Volatile.Read(ref _uploadsInProgress) > 0;
    public string? CurrentDemoName { get; private set; }
    public string? CurrentDemoPath { get; private set; }

    public DemoManager(BasePlugin plugin, BricsConfig config)
    {
        _plugin = plugin;
        _config = config;
        _httpClient = new HttpClient
        {
            // Cada tentativa usa um timeout proprio, calculado pelo tamanho do arquivo.
            Timeout = Timeout.InfiniteTimeSpan
        };
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("BricsPlugin/2.4.5");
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
            Console.WriteLine("[Brics] [Demo] Gravacao ignorada: DemoEnabled esta desativado");
            return;
        }

        if (IsStarting || IsRecording || IsFinalizing)
        {
            Console.WriteLine($"[Brics] [Demo] Solicitacao ignorada: operacao em andamento para {CurrentDemoName}");
            return;
        }

        try
        {
            var paths = ResolveDemoPaths();
            Directory.CreateDirectory(paths.AbsoluteDirectory);

            var resolvedMatchId = string.IsNullOrWhiteSpace(matchId) ? "unknown" : matchId;
            var resolvedMap = string.IsNullOrWhiteSpace(mapName) ? Server.MapName : mapName;
            var demoName = BuildDemoName(resolvedMatchId, resolvedMap, team1Name, team2Name);
            var absolutePath = Path.Combine(paths.AbsoluteDirectory, demoName);
            var relativePath = $"{paths.RelativeDirectory}/{demoName}";

            ArchiveExistingDemo(absolutePath, paths.AbsoluteDirectory);

            _currentContext = new DemoRecordingContext(
                demoName,
                absolutePath,
                relativePath,
                resolvedMatchId,
                resolvedMap ?? "unknown",
                team1Name ?? string.Empty,
                team2Name ?? string.Empty,
                new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously));

            CurrentDemoName = demoName;
            CurrentDemoPath = absolutePath;
            IsStarting = true;
            _recordCommandSent = false;

            var generation = ++_startGeneration;
            Console.WriteLine($"[Brics] [Demo] Preparando SourceTV | arquivo={absolutePath}");
            TryStartWhenSourceTvIsReady(generation, attempt: 0);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Brics] [Demo] Falha ao preparar gravacao: {ex.Message}");
            ClearActiveState();
        }
    }

    public void StopDemo(string reason = "solicitacao")
    {
        ++_startGeneration;

        if (IsFinalizing)
        {
            Console.WriteLine($"[Brics] [Demo] Finalizacao ja esta em andamento: {CurrentDemoName}");
            return;
        }

        var context = _currentContext;
        if (context == null)
            return;

        if (!_recordCommandSent)
        {
            Console.WriteLine($"[Brics] [Demo] Inicio pendente cancelado | motivo={reason}");
            context.FileFinalization.TrySetResult(false);
            ClearActiveState();
            return;
        }

        try
        {
            Server.ExecuteCommand("tv_stoprecord");
            Console.WriteLine($"[Brics] [Demo] Comando de parada enviado: {context.DemoName} | motivo={reason}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Brics] [Demo] Erro ao parar gravacao: {ex.Message}");
        }

        IsStarting = false;
        IsRecording = false;
        IsFinalizing = true;
        _recordCommandSent = false;
        _ = FinalizeAndUploadAsync(context);
    }

    public async Task WaitForFileFinalizationAsync(TimeSpan timeout)
    {
        var finalization = _currentContext?.FileFinalization.Task;
        if (finalization == null || finalization.IsCompleted)
            return;

        try
        {
            var finalized = await finalization.WaitAsync(timeout);
            Console.WriteLine(finalized
                ? "[Brics] [Demo] Arquivo confirmado antes da troca de mapa"
                : "[Brics] [Demo] Nao havia gravacao pendente antes da troca de mapa");
        }
        catch (TimeoutException)
        {
            Console.WriteLine(
                $"[Brics] [Demo] Limite de {timeout.TotalSeconds:F0}s atingido aguardando o arquivo; continuando a troca de mapa");
        }
    }

    private void TryStartWhenSourceTvIsReady(int generation, int attempt)
    {
        if (!IsStarting || generation != _startGeneration || _currentContext == null)
            return;

        if (SourceTvManager.IsConnected())
        {
            try
            {
                Server.ExecuteCommand($"tv_record \"{_currentContext.RelativePath}\"");
                _recordCommandSent = true;
                Console.WriteLine($"[Brics] [Demo] Comando de gravacao enviado: {_currentContext.RelativePath}");
                ConfirmRecordingFile(generation, attempt: 0);
            }
            catch (Exception ex)
            {
                FailStart($"erro ao executar tv_record: {ex.Message}");
            }

            return;
        }

        if (attempt == 0)
        {
            Console.WriteLine("[Brics] [Demo] SourceTV ausente; solicitando inicializacao");
            SourceTvManager.Restart(_plugin, "DemoStart");
        }

        if (attempt >= MaxSourceTvAttempts)
        {
            FailStart("SourceTV nao conectou em 5 segundos");
            return;
        }

        _plugin.AddTimer(RetrySeconds, () => TryStartWhenSourceTvIsReady(generation, attempt + 1));
    }

    private void ConfirmRecordingFile(int generation, int attempt)
    {
        if (!IsStarting || generation != _startGeneration || _currentContext == null)
            return;

        var fileLength = GetFileLength(_currentContext.AbsolutePath);
        if (fileLength > 0)
        {
            IsStarting = false;
            IsRecording = true;
            Console.WriteLine($"[Brics] [Demo] Gravacao confirmada: {_currentContext.AbsolutePath} ({fileLength} bytes)");
            return;
        }

        if (attempt >= MaxFileConfirmationAttempts)
        {
            FailStart("arquivo da demo nao foi criado em 10 segundos");
            return;
        }

        _plugin.AddTimer(RetrySeconds, () => ConfirmRecordingFile(generation, attempt + 1));
    }

    private void FailStart(string reason)
    {
        if (_recordCommandSent)
        {
            try
            {
                Server.ExecuteCommand("tv_stoprecord");
            }
            catch
            {
                // A falha original e mais relevante para o log.
            }
        }

        Console.WriteLine($"[Brics] [Demo] Gravacao nao iniciada: {reason}");
        _currentContext?.FileFinalization.TrySetResult(false);
        ClearActiveState();
    }

    private async Task FinalizeAndUploadAsync(DemoRecordingContext context)
    {
        var activeStateCleared = false;

        try
        {
            var stableLength = await WaitForStableFileAsync(context.AbsolutePath);
            if (stableLength <= 0)
            {
                Console.WriteLine($"[Brics] [Demo] Arquivo nao encontrado ou vazio apos a parada: {context.AbsolutePath}");
                return;
            }

            Console.WriteLine($"[Brics] [Demo] Arquivo finalizado: {context.AbsolutePath} ({stableLength} bytes)");
            context.FileFinalization.TrySetResult(true);

            if (ReferenceEquals(_currentContext, context))
            {
                ClearActiveState();
                activeStateCleared = true;
            }

            if (string.IsNullOrWhiteSpace(_config.DemoApiUrl))
            {
                Console.WriteLine("[Brics] [Demo] Upload ignorado: DemoApiUrl nao configurada; arquivo preservado localmente");
                return;
            }

            Interlocked.Increment(ref _uploadsInProgress);
            try
            {
                await UploadDemoFileAsync(context);
            }
            finally
            {
                Interlocked.Decrement(ref _uploadsInProgress);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Brics] [Demo] Erro ao finalizar demo: {ex.Message}");
        }
        finally
        {
            context.FileFinalization.TrySetResult(false);
            if (!activeStateCleared && ReferenceEquals(_currentContext, context))
                ClearActiveState();
        }
    }

    private static async Task<long> WaitForStableFileAsync(string path)
    {
        long previousLength = -1;

        for (var attempt = 0; attempt < MaxFinalizationAttempts; attempt++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(500));
            var currentLength = GetFileLength(path);

            if (currentLength > 0 && currentLength == previousLength)
                return currentLength;

            previousLength = currentLength;
        }

        return GetFileLength(path);
    }

    private async Task UploadDemoFileAsync(DemoRecordingContext context)
    {
        var fileLength = GetFileLength(context.AbsolutePath);
        if (fileLength <= 0)
        {
            Console.WriteLine($"[Brics] [Demo] Upload cancelado: arquivo ausente ou vazio em {context.AbsolutePath}");
            return;
        }

        var attemptTimeout = CalculateUploadTimeout(fileLength);

        for (var attempt = 1; attempt <= MaxUploadAttempts; attempt++)
        {
            var stopwatch = Stopwatch.StartNew();
            Console.WriteLine(
                $"[Brics] [Demo] Iniciando upload ({attempt}/{MaxUploadAttempts}) | " +
                $"match={context.MatchId} | arquivo={context.DemoName} | bytes={fileLength} | " +
                $"timeout={(int)attemptTimeout.TotalSeconds}s | destino={_config.DemoApiUrl}");

            try
            {
                using var timeout = new CancellationTokenSource(attemptTimeout);
                using var request = new HttpRequestMessage(HttpMethod.Post, _config.DemoApiUrl);
                if (!string.IsNullOrWhiteSpace(_config.DemoApiToken))
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _config.DemoApiToken);

                using var form = new MultipartFormDataContent();
                form.Add(new StringContent(context.DemoName, Encoding.UTF8), "demo_name");
                form.Add(new StringContent(context.MatchId, Encoding.UTF8), "match_id");
                form.Add(new StringContent(context.MapName, Encoding.UTF8), "map");
                form.Add(new StringContent(context.Team1Name, Encoding.UTF8), "team1");
                form.Add(new StringContent(context.Team2Name, Encoding.UTF8), "team2");
                form.Add(new StringContent("disponivel", Encoding.UTF8), "status");

                await using var stream = new FileStream(
                    context.AbsolutePath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read,
                    bufferSize: 81920,
                    useAsync: true);
                using var fileContent = new StreamContent(stream);
                fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
                fileContent.Headers.ContentLength = stream.Length;
                form.Add(fileContent, "demo", context.DemoName);
                request.Content = form;

                using var response = await _httpClient.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    timeout.Token);
                var responseBody = await response.Content.ReadAsStringAsync(timeout.Token);

                if (response.IsSuccessStatusCode)
                {
                    Console.WriteLine(
                        $"[Brics] [Demo] Arquivo enviado para API: {context.DemoName} | " +
                        $"HTTP {(int)response.StatusCode} | bytes={fileLength} | tempo={stopwatch.Elapsed.TotalSeconds:F1}s");
                    return;
                }

                Console.WriteLine(
                    $"[Brics] [Demo] Upload falhou ({attempt}/{MaxUploadAttempts}) | " +
                    $"HTTP {(int)response.StatusCode} {response.StatusCode} | tempo={stopwatch.Elapsed.TotalSeconds:F1}s | " +
                    $"resposta={TrimForLog(responseBody)}");
            }
            catch (OperationCanceledException)
            {
                Console.WriteLine(
                    $"[Brics] [Demo] Upload expirou ({attempt}/{MaxUploadAttempts}) apos " +
                    $"{stopwatch.Elapsed.TotalSeconds:F1}s; o arquivo local foi preservado");
            }
            catch (Exception ex)
            {
                Console.WriteLine(
                    $"[Brics] [Demo] Upload falhou ({attempt}/{MaxUploadAttempts}) apos " +
                    $"{stopwatch.Elapsed.TotalSeconds:F1}s: {ex.GetType().Name}: {ex.Message}");
            }

            if (attempt < MaxUploadAttempts)
            {
                Console.WriteLine($"[Brics] [Demo] Nova tentativa em {attempt * 2}s: {context.DemoName}");
                await Task.Delay(TimeSpan.FromSeconds(attempt * 2));
            }
        }

        Console.WriteLine($"[Brics] [Demo] Upload abandonado apos {MaxUploadAttempts} tentativas; arquivo mantido em {context.AbsolutePath}");
    }

    private static TimeSpan CalculateUploadTimeout(long fileLength)
    {
        // Reserva 90 segundos e acrescenta aproximadamente 1 segundo por MiB.
        // Assim demos grandes nao herdam um limite curto, mas nenhuma tentativa fica infinita.
        var sizeInMebibytes = (long)Math.Ceiling(fileLength / (1024d * 1024d));
        var timeoutSeconds = Math.Clamp(
            MinimumUploadTimeoutSeconds + sizeInMebibytes,
            MinimumUploadTimeoutSeconds,
            MaximumUploadTimeoutSeconds);

        return TimeSpan.FromSeconds(timeoutSeconds);
    }

    private static string TrimForLog(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "(vazia)";

        const int maxLength = 500;
        var singleLine = value.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return singleLine.Length <= maxLength ? singleLine : $"{singleLine[..maxLength]}...";
    }

    private (string AbsoluteDirectory, string RelativeDirectory) ResolveDemoPaths()
    {
        var configuredFolder = string.IsNullOrWhiteSpace(_config.DemoFolder)
            ? "Brics/demos"
            : _config.DemoFolder.Trim();

        if (Path.IsPathRooted(configuredFolder) || configuredFolder.Contains("..", StringComparison.Ordinal))
            throw new InvalidOperationException("DemoFolder deve ser um caminho relativo dentro de counterstrikesharp/data");

        var gameCsgoDirectory = Path.GetFullPath(Path.Combine(Server.GameDirectory, "csgo"));
        var dataRoot = Path.GetFullPath(Path.Combine(gameCsgoDirectory, "addons", "counterstrikesharp", "data"));
        var absoluteDirectory = Path.GetFullPath(Path.Combine(dataRoot, configuredFolder));
        var requiredPrefix = dataRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;

        if (!absoluteDirectory.StartsWith(requiredPrefix, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("DemoFolder escapou da pasta counterstrikesharp/data");

        var relativeDirectory = Path.GetRelativePath(gameCsgoDirectory, absoluteDirectory)
            .Replace('\\', '/')
            .TrimEnd('/');

        return (absoluteDirectory, relativeDirectory);
    }

    private static void ArchiveExistingDemo(string absolutePath, string demoDirectory)
    {
        if (!File.Exists(absolutePath))
            return;

        var archiveDirectory = Path.Combine(demoDirectory, "archive");
        Directory.CreateDirectory(archiveDirectory);
        var archivedName = $"{Path.GetFileNameWithoutExtension(absolutePath)}-{DateTime.Now:yyyyMMdd-HHmmssfff}.dem";
        var archivedPath = Path.Combine(archiveDirectory, archivedName);
        File.Move(absolutePath, archivedPath);
        Console.WriteLine($"[Brics] [Demo] Demo anterior arquivada: {archivedPath}");
    }

    private static long GetFileLength(string path)
    {
        try
        {
            var file = new FileInfo(path);
            return file.Exists ? file.Length : -1;
        }
        catch
        {
            return -1;
        }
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

    private void ClearActiveState()
    {
        IsStarting = false;
        IsRecording = false;
        IsFinalizing = false;
        CurrentDemoName = null;
        CurrentDemoPath = null;
        _currentContext = null;
        _recordCommandSent = false;
    }

    private sealed record DemoRecordingContext(
        string DemoName,
        string AbsolutePath,
        string RelativePath,
        string MatchId,
        string MapName,
        string Team1Name,
        string Team2Name,
        TaskCompletionSource<bool> FileFinalization);
}
