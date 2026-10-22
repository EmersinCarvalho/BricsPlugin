using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using System.Text;

namespace Brics.Managers;

/// <summary>
/// Remove somente bots jogaveis. O cliente SourceTV/GOTV e identificado por
/// IsHLTV e nunca deve ser desconectado por este gerenciador.
/// </summary>
public static class GameplayBotManager
{
    private const string ConfigBeginMarker = "// BEGIN BRICS NO GAMEPLAY BOTS";
    private const string ConfigEndMarker = "// END BRICS NO GAMEPLAY BOTS";

    public static bool EnsureCompetitiveServerConfig()
    {
        try
        {
            var gameCsgoDirectory = Path.GetFullPath(Path.Combine(Server.GameDirectory, "csgo"));
            var cfgDirectory = Path.Combine(gameCsgoDirectory, "cfg");
            var configPath = Path.Combine(cfgDirectory, "gamemode_competitive_server.cfg");
            Directory.CreateDirectory(cfgDirectory);

            var existing = File.Exists(configPath)
                ? File.ReadAllText(configPath)
                : string.Empty;
            if (existing.Contains(ConfigBeginMarker, StringComparison.Ordinal))
                return true;

            var block = string.Join(Environment.NewLine,
                ConfigBeginMarker,
                "bot_quota_mode normal",
                "bot_quota 0",
                "bot_kick",
                ConfigEndMarker,
                string.Empty);
            var separator = existing.Length > 0 &&
                !existing.EndsWith('\n') && !existing.EndsWith('\r')
                    ? Environment.NewLine
                    : string.Empty;

            File.AppendAllText(configPath, separator + block, new UTF8Encoding(false));
            Console.WriteLine($"[Brics] [Bots] Protecao competitiva instalada em: {configPath}");
            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Brics] [Bots] Falha ao instalar gamemode_competitive_server.cfg: {ex.GetType().Name}: {ex.Message}");
            return false;
        }
    }

    public static void ConfigureNoGameplayBots(string context)
    {
        // Impede o servidor/modo de jogo de repor os bots jogaveis.
        // SourceTV/GOTV nao faz parte da quota de bots do jogo.
        Server.ExecuteCommand("bot_quota_mode normal");
        Server.ExecuteCommand("bot_quota 0");
        // Use o comando nativo durante a carga do mapa. Ele nao remove SourceTV
        // e evita percorrer/kickar controllers enquanto o jogo ainda os cria.
        Server.ExecuteCommand("bot_kick");
        Console.WriteLine($"[Brics] [Bots] Quota zero e bot_kick aplicados em {context}");
    }

    public static void SchedulePostMapEnforcement(BasePlugin plugin, string context)
    {
        // OnMapStart ocorre antes de gamemode_competitive.cfg. Esse arquivo pode
        // repor bot_quota e criar um bot quando os clientes sao reativados.
        foreach (var delay in new[] { 0.1f, 0.5f, 1.0f })
        {
            plugin.AddTimer(delay, () =>
                ConfigureNoGameplayBots($"{context} +{delay:0.0}s"));
        }
    }

    public static bool RemoveIfGameplayBot(CCSPlayerController? player, string context)
    {
        if (player == null || !player.IsValid || !player.IsBot || player.IsHLTV)
            return false;

        var playerName = player.PlayerName;
        Server.ExecuteCommand($"kickid {player.UserId}");
        Console.WriteLine($"[Brics] [Bots] Bot jogavel removido em {context}: {playerName}");
        return true;
    }

    public static void RemoveAllGameplayBots(string context)
    {
        foreach (var player in Utilities.GetPlayers().ToList())
            RemoveIfGameplayBot(player, context);
    }
}
