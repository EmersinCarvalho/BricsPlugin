using CounterStrikeSharp.API.Core;

namespace Brics.Managers;

public class DemoStorageManager : IDemoStorageManager
{
    private readonly BasePlugin _plugin;
    private readonly BricsConfig _config;

    public DemoStorageManager(BasePlugin plugin, BricsConfig config)
    {
        _plugin = plugin;
        _config = config;
    }

    public void StoreDemo(string demoName)
    {
        if (!_config.DemoServerStorageEnabled)
            return;

        if (string.IsNullOrWhiteSpace(demoName) || demoName.Contains('/') || demoName.Contains('\\') || demoName.Contains(".."))
        {
            Console.WriteLine($"[Brics] [DemoStorage] Nome de demo invalido para armazenamento: {demoName}");
            return;
        }

        try
        {
            var storageFolder = ResolveStorageFolder();
            Directory.CreateDirectory(storageFolder);

            var sourcePath = FindDemoFile(demoName, storageFolder);
            if (sourcePath == null)
            {
                Console.WriteLine($"[Brics] [DemoStorage] Demo nao encontrada para copiar: {demoName}");
                ApplyRetention(storageFolder);
                return;
            }

            var destinationPath = Path.Combine(storageFolder, demoName);
            if (!PathsAreEqual(sourcePath, destinationPath))
            {
                File.Copy(sourcePath, destinationPath, overwrite: true);
                Console.WriteLine($"[Brics] [DemoStorage] Demo copiada para pasta local: {destinationPath}");
            }
            else
            {
                Console.WriteLine($"[Brics] [DemoStorage] Demo ja esta na pasta local: {destinationPath}");
            }

            ApplyRetention(storageFolder);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Brics] [DemoStorage] Erro ao armazenar demo: {ex.Message}");
        }
    }

    private string ResolveStorageFolder()
    {
        var configuredFolder = string.IsNullOrWhiteSpace(_config.DemoServerStorageFolder)
            ? "demos"
            : _config.DemoServerStorageFolder.Trim();

        if (Path.IsPathRooted(configuredFolder))
            return Path.GetFullPath(configuredFolder);

        return Path.GetFullPath(Path.Combine(_plugin.ModuleDirectory, configuredFolder));
    }

    private string? FindDemoFile(string demoName, string storageFolder)
    {
        var candidates = new List<string>
        {
            Path.Combine(storageFolder, demoName),
            Path.Combine(Environment.CurrentDirectory, demoName),
            Path.Combine(AppContext.BaseDirectory, demoName),
            Path.Combine(_plugin.ModuleDirectory, demoName)
        };

        var current = new DirectoryInfo(_plugin.ModuleDirectory);
        for (var i = 0; i < 8 && current != null; i++, current = current.Parent)
            candidates.Add(Path.Combine(current.FullName, demoName));

        foreach (var candidate in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (File.Exists(candidate))
                return Path.GetFullPath(candidate);
        }

        return null;
    }

    private void ApplyRetention(string storageFolder)
    {
        var maxFiles = Math.Max(1, _config.DemoServerStorageMaxFiles);
        var demos = Directory
            .EnumerateFiles(storageFolder, "*.dem", SearchOption.TopDirectoryOnly)
            .Select(path => new FileInfo(path))
            .OrderByDescending(file => file.CreationTimeUtc == DateTime.MinValue ? file.LastWriteTimeUtc : file.CreationTimeUtc)
            .ThenByDescending(file => file.LastWriteTimeUtc)
            .ToList();

        foreach (var demo in demos.Skip(maxFiles))
        {
            try
            {
                demo.Delete();
                Console.WriteLine($"[Brics] [DemoStorage] Demo antiga removida por retencao: {demo.Name}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Brics] [DemoStorage] Erro ao remover demo antiga {demo.Name}: {ex.Message}");
            }
        }
    }

    private static bool PathsAreEqual(string firstPath, string secondPath)
    {
        return string.Equals(
            Path.GetFullPath(firstPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            Path.GetFullPath(secondPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            StringComparison.OrdinalIgnoreCase);
    }
}
