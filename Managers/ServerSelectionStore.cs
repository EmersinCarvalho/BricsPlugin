using System.Text.Json;
using System.Text.Json.Serialization;
using CounterStrikeSharp.API;
using Brics.Models;

namespace Brics.Managers;

public sealed class ServerSelectionStore
{
    private readonly string _filePath;
    private readonly string _legacyFilePath;
    private readonly bool _changedSelectionPath;

    public string FilePath { get; private set; }
    public int InstancePort { get; }

    public ServerSelectionStore()
        : this(Server.GameDirectory, ResolveInstancePort(Environment.GetCommandLineArgs()))
    {
    }

    internal ServerSelectionStore(string gameDirectory, int instancePort)
    {
        InstancePort = instancePort;
        var gamePath = Path.GetFullPath(gameDirectory);
        // Server.GameDirectory pode apontar para game/ ou diretamente para game/csgo/.
        var csgoPath = Path.GetFileName(Path.TrimEndingDirectorySeparator(gamePath))
            .Equals("csgo", StringComparison.OrdinalIgnoreCase)
            ? gamePath
            : Path.Combine(gamePath, "csgo");
        var fileName = $"server-selection-{InstancePort}.json";
        _filePath = Path.Combine(csgoPath, "addons", "counterstrikesharp", "data", "Brics", fileName);
        FilePath = _filePath;
        _changedSelectionPath = csgoPath != gamePath;
        // Versoes anteriores gravavam na pasta ao lado de csgo/ (ou em csgo/csgo/).
        _legacyFilePath = Path.Combine(
            _changedSelectionPath ? gamePath : Path.Combine(gamePath, "csgo"),
            "addons", "counterstrikesharp", "data", "Brics", fileName);
    }

    public long? Load()
    {
        FilePath = _filePath;
        if (File.Exists(_filePath))
        {
            var current = Read(_filePath);
            if (!_changedSelectionPath || !File.Exists(_legacyFilePath))
                return current;

            var previous = Read(_legacyFilePath);
            if (!previous.HasValue || previous == current)
                return current;

            // Uma troca de versao pode deixar duas selecoes distintas na mesma porta.
            // Preserve os dois arquivos e respeite a ultima escolha do administrador.
            if (!current.HasValue || File.GetLastWriteTimeUtc(_legacyFilePath) > File.GetLastWriteTimeUtc(_filePath))
                FilePath = _legacyFilePath;
            Console.WriteLine($"[Brics] [Server] Selecao divergente na porta {InstancePort}: atual={current}, anterior={previous}. Usando {FilePath}");
            return FilePath == _legacyFilePath ? previous : current;
        }

        if (!File.Exists(_legacyFilePath))
            return null;

        var legacyServerId = Read(_legacyFilePath);
        if (legacyServerId.HasValue)
        {
            FilePath = _legacyFilePath;
            if (Save(legacyServerId.Value, out var error))
                Console.WriteLine($"[Brics] [Server] Selecao migrada de {_legacyFilePath} para {_filePath}");
            else
                Console.WriteLine($"[Brics] [Server] Falha ao migrar selecao para {_filePath}: {error}");
        }
        return legacyServerId;
    }

    private static long? Read(string filePath)
    {
        try
        {
            var selection = JsonSerializer.Deserialize<ServerSelection>(File.ReadAllText(filePath));
            if (selection == null || !RoomClosePayload.IsValidId(selection.ServerId))
            {
                Console.WriteLine($"[Brics] [Server] Selecao invalida ignorada: {filePath}");
                return null;
            }

            return selection.ServerId;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Brics] [Server] Falha ao ler selecao persistida em {filePath}: {ex.Message}");
            return null;
        }
    }

    public bool Save(long serverId, out string? error)
    {
        error = null;
        if (!RoomClosePayload.IsValidId(serverId))
        {
            error = "ID de servidor invalido.";
            return false;
        }

        try
        {
            var directory = Path.GetDirectoryName(_filePath)!;
            Directory.CreateDirectory(directory);
            var temporaryPath = _filePath + ".tmp";
            var json = JsonSerializer.Serialize(new ServerSelection(serverId), new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(temporaryPath, json);
            File.Move(temporaryPath, _filePath, overwrite: true);
            FilePath = _filePath;
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    internal static int ResolveInstancePort(string[] args)
    {
        for (var index = 0; index < args.Length; index++)
        {
            var argument = args[index];
            if ((argument.Equals("-port", StringComparison.OrdinalIgnoreCase) ||
                 argument.Equals("+hostport", StringComparison.OrdinalIgnoreCase) ||
                 argument.Equals("-hostport", StringComparison.OrdinalIgnoreCase)) &&
                index + 1 < args.Length && int.TryParse(args[index + 1], out var separatePort) && separatePort is > 0 and <= 65535)
            {
                return separatePort;
            }

            foreach (var prefix in new[] { "-port=", "+hostport=", "-hostport=" })
            {
                if (argument.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(argument[prefix.Length..], out var inlinePort) && inlinePort is > 0 and <= 65535)
                {
                    return inlinePort;
                }
            }
        }

        return Environment.GetEnvironmentVariable("BRICS_INSTANCE_PORT") is { } value &&
               int.TryParse(value, out var environmentPort) && environmentPort is > 0 and <= 65535
            ? environmentPort
            : 27015;
    }

    private sealed record ServerSelection(
        [property: JsonPropertyName("server_id")] long ServerId);
}
