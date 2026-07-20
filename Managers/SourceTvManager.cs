using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;

namespace Brics.Managers;

/// <summary>
/// Mantem o SourceTV ativo quando o Brics remove os bots comuns do servidor.
/// No ambiente de producao, bot_quota 0 tambem expulsava o controlador HLTV.
/// </summary>
public static class SourceTvManager
{
    public static bool IsConnected()
    {
        return Utilities.GetPlayers().Any(player =>
            player != null && player.IsValid && player.IsHLTV);
    }

    public static void ConfigureBotFreeMode(BasePlugin plugin, string context)
    {
        Server.ExecuteCommand("tv_enable_dynamic 1");
        Server.ExecuteCommand("tv_enable 1");
        Server.ExecuteCommand("bot_quota_mode normal");
        Server.ExecuteCommand("bot_join_after_player 0");

        RemoveGameBots(context);
        Server.ExecuteCommand("bot_quota 0");

        plugin.AddTimer(0.25f, () =>
        {
            if (!IsConnected())
            {
                Console.WriteLine($"[Brics] [SourceTV] SourceTV ausente em {context}; solicitando reinicializacao dinamica");
                Restart(plugin, context);
                return;
            }

            RemoveGameBots(context);
            Console.WriteLine($"[Brics] [SourceTV] SourceTV detectado em {context}; quota de bots comuns mantida em zero");
        });
    }

    public static void Restart(BasePlugin plugin, string context)
    {
        Server.ExecuteCommand("tv_enable_dynamic 1");
        Server.ExecuteCommand("bot_quota_mode normal");
        Server.ExecuteCommand("bot_quota 0");
        Server.ExecuteCommand("tv_enable 0");

        plugin.AddTimer(0.20f, () =>
        {
            Server.ExecuteCommand("tv_enable 1");

            plugin.AddTimer(0.75f, () =>
            {
                if (IsConnected())
                {
                    RemoveGameBots(context);
                    Console.WriteLine($"[Brics] [SourceTV] SourceTV reinicializado em {context}; nenhum bot de jogo permitido");
                }
                else
                {
                    Console.WriteLine($"[Brics] [SourceTV] SourceTV ainda nao esta conectado em {context}");
                }
            });
        });
    }

    private static void RemoveGameBots(string context)
    {
        var bots = Utilities.GetPlayers()
            .Where(player => player != null && player.IsValid && player.IsBot && !player.IsHLTV)
            .ToList();

        foreach (var bot in bots)
            Server.ExecuteCommand($"kickid {bot.UserId}");

        if (bots.Count > 0)
            Console.WriteLine($"[Brics] [SourceTV] {bots.Count} bot(s) comum(ns) removido(s) em {context}; HLTV preservado");
    }
}
