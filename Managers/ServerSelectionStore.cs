using System.Text.Json;
using System.Text.Json.Serialization;
using CounterStrikeSharp.API;
using Brics.Models;

namespace Brics.Managers;

public sealed class ServerSelectionStore
{
    private readonly string _filePath;

    public string FilePath => _filePath;
    public int InstancePort { get; }

    public ServerSelectionStore()
    {
        InstancePort = ResolveInstancePort(Environment.GetCommandLineArgs());
        var gameCsgoDirectory = Path.GetFullPath(Path.Combine(Server.GameDirectory, "csgo"));
        var directory = Path.Combine(gameCsgoDirectory, "addons", "counterstrikesharp", "data", "Brics");
        _filePath = Path.Combine(directory, $"server-selection-{InstancePort}.json");
    }

    public long? Load()
    {
        if (!File.Exists(_filePath))
            return null;

        try
        {
            var selection = JsonSerializer.Deserialize<ServerSelection>(File.ReadAllText(_filePath));
            if (selection == null || !RoomClosePayload.IsValidId(selection.ServerId))
            {
                Console.WriteLine($"[Brics] [Server] Selecao invalida ignorada: {_filePath}");
                return null;
            }

            return selection.ServerId;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Brics] [Server] Falha ao ler selecao persistida: {ex.Message}");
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
