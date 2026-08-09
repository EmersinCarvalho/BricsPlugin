using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;

namespace Brics.Managers;

public static class SourceTvManager
{
    public static bool IsConnected()
    {
        return Utilities.GetPlayers().Any(player =>
            player != null && player.IsValid && player.IsHLTV);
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
                Console.WriteLine(IsConnected()
                    ? $"[Brics] [SourceTV] SourceTV conectado em {context}"
                    : $"[Brics] [SourceTV] SourceTV ainda ausente em {context}");
            });
        });
    }
}
