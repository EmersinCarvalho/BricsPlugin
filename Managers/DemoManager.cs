using System.Text.RegularExpressions;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;

namespace Brics.Managers;

/// <summary>
/// Gravador local de demos SourceTV. Nao envia, copia ou remove arquivos.
/// </summary>
public class DemoManager : IDemoManager
{
    private const int MaxSourceTvAttempts = 20;
    private const float SourceTvRetrySeconds = 0.25f;

    private readonly BasePlugin _plugin;
    private readonly BricsConfig _config;
    private string? _currentMatchId;
    private string? _currentMapName;
    private string? _currentRelativePath;
    private int _startGeneration;

    public bool IsStarting { get; private set; }
    public bool IsRecording { get; private set; }
    public string? CurrentDemoName { get; private set; }

    public DemoManager(BasePlugin plugin, BricsConfig config)
    {
        _plugin = plugin;
        _config = config;
    }

    public void StartDemo(string? matchId = null, string? mapName = null)
    {
        if (!_config.DemoEnabled)
        {
            Console.WriteLine("[Brics] [Demo] Gravacao ignorada: demo_enabled esta desativado");
            return;
        }

        if (IsRecording || IsStarting)
        {
            Console.WriteLine($"[Brics] [Demo] Solicitacao ignorada: ja esta gravando ou preparando {CurrentDemoName}");
            return;
        }

        try
        {
            var paths = ResolveDemoPaths();
            Directory.CreateDirectory(paths.AbsoluteDirectory);

            _currentMatchId = string.IsNullOrWhiteSpace(matchId) ? null : matchId;
            _currentMapName = string.IsNullOrWhiteSpace(mapName) ? Server.MapName : mapName;
            CurrentDemoName = BuildDemoName(_currentMatchId, _currentMapName);
            _currentRelativePath = $"{paths.RelativeDirectory}/{CurrentDemoName}";

            IsStarting = true;
            var generation = ++_startGeneration;
            TryStartWhenSourceTvIsReady(generation, attempt: 0);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Brics] [Demo] Falha ao preparar gravacao local: {ex.Message}");
            ClearState();
        }
    }

    public void StopDemo(string reason = "solicitacao")
    {
        ++_startGeneration;

        if (IsStarting && !IsRecording)
        {
            Console.WriteLine($"[Brics] [Demo] Inicio pendente cancelado | motivo={reason}");
            ClearState();
            return;
        }

        if (!IsRecording)
            return;

        var demoName = CurrentDemoName;

        try
        {
            Server.ExecuteCommand("tv_stoprecord");
            Console.WriteLine($"[Brics] [Demo] Comando de parada enviado: {demoName} | motivo={reason}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Brics] [Demo] Falha ao enviar comando de parada para {demoName}: {ex.Message}");
        }
        finally
        {
            ClearState();
        }
    }

    private void TryStartWhenSourceTvIsReady(int generation, int attempt)
    {
        if (!IsStarting || generation != _startGeneration)
            return;

        if (SourceTvManager.IsConnected())
        {
            try
            {
                Server.ExecuteCommand($"tv_record \"{_currentRelativePath}\"");
                IsStarting = false;
                IsRecording = true;
                Console.WriteLine($"[Brics] [Demo] Comando de gravacao enviado: {CurrentDemoName} | caminho={_currentRelativePath}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Brics] [Demo] Falha ao enviar comando de gravacao: {ex.Message}");
                ClearState();
            }

            return;
        }

        if (attempt == 0)
        {
            Console.WriteLine("[Brics] [Demo] SourceTV ausente antes do live; aguardando reinicializacao");
            SourceTvManager.Restart(_plugin, "DemoStart");
        }

        if (attempt >= MaxSourceTvAttempts)
        {
            Console.WriteLine("[Brics] [Demo] Gravacao cancelada: SourceTV nao conectou em 5 segundos");
            ClearState();
            return;
        }

        _plugin.AddTimer(SourceTvRetrySeconds, () =>
            TryStartWhenSourceTvIsReady(generation, attempt + 1));
    }

    private (string AbsoluteDirectory, string RelativeDirectory) ResolveDemoPaths()
    {
        var configuredFolder = string.IsNullOrWhiteSpace(_config.DemoFolder)
            ? "brics/demos"
            : _config.DemoFolder.Trim();

        if (Path.IsPathRooted(configuredFolder) || configuredFolder.Contains(".."))
            throw new InvalidOperationException("demo_folder deve ser um caminho relativo dentro de counterstrikesharp/data");

        var dataRoot = Path.GetFullPath(Path.Combine(
            Server.GameDirectory,
            "csgo",
            "addons",
            "counterstrikesharp",
            "data"));

        var absoluteDirectory = Path.GetFullPath(Path.Combine(dataRoot, configuredFolder));
        var requiredPrefix = dataRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;

        if (!absoluteDirectory.StartsWith(requiredPrefix, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("demo_folder escapou da pasta counterstrikesharp/data");

        var relativeDirectory = Path.GetRelativePath(
                Path.Combine(Server.GameDirectory, "csgo"),
                absoluteDirectory)
            .Replace('\\', '/')
            .TrimEnd('/');

        return (absoluteDirectory, relativeDirectory);
    }

    private string BuildDemoName(string? matchId, string? mapName)
    {
        var prefix = SanitizeNamePart(_config.DemoPrefix);
        if (string.IsNullOrWhiteSpace(prefix))
            prefix = "brics";

        var safeMap = SanitizeNamePart(mapName ?? "unknown");
        if (string.IsNullOrWhiteSpace(safeMap))
            safeMap = "unknown";

        var parts = new List<string>
        {
            prefix,
            DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss"),
            safeMap
        };

        if (!string.IsNullOrWhiteSpace(matchId))
            parts.Add($"match_{SanitizeNamePart(matchId)}");

        return $"{string.Join("_", parts)}.dem";
    }

    private static string SanitizeNamePart(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var sanitized = Regex.Replace(value.Trim(), "\\s+", string.Empty);
        sanitized = sanitized.Replace("/", string.Empty).Replace("\\", string.Empty).Replace("..", string.Empty);
        sanitized = Regex.Replace(sanitized, "[^A-Za-z0-9_-]", string.Empty);
        sanitized = Regex.Replace(sanitized, "_+", "_");
        sanitized = Regex.Replace(sanitized, "-+", "-");
        return sanitized.Trim('_', '-');
    }

    private void ClearState()
    {
        IsStarting = false;
        IsRecording = false;
        CurrentDemoName = null;
        _currentMatchId = null;
        _currentMapName = null;
        _currentRelativePath = null;
    }
}
