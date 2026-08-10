using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;

namespace Brics.Managers;

/// <summary>
/// Remove somente bots jogaveis. O cliente SourceTV/GOTV e identificado por
/// IsHLTV e nunca deve ser desconectado por este gerenciador.
/// </summary>
public static class GameplayBotManager
{
    public static void ConfigureNoGameplayBots(string context)
    {
        // Impede o servidor/modo de jogo de repor os bots jogaveis.
        // SourceTV/GOTV nao faz parte da quota de bots do jogo.
        Server.ExecuteCommand("bot_quota_mode normal");
        Server.ExecuteCommand("bot_quota 0");
        RemoveAllGameplayBots(context);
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
