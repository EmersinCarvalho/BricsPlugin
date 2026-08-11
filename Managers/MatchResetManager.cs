using CounterStrikeSharp.API;

namespace Brics.Managers;

public static class MatchResetManager
{
    private const string WarmupMap = "de_mirage";

    public static void ResetToInitialState(
        IMatchManager? matchManager,
        IWarmupManager? warmupManager,
        IKnifeRoundManager? knifeRoundManager,
        IMatchRoundLiveManager? matchRoundLiveManager,
        string reason,
        bool announce,
        TimeSpan? demoFinalizationTimeout = null)
    {
        if (announce)
            Server.PrintToChatAll(reason);

        Console.WriteLine($"[Brics] Resetando partida: {reason}");

        matchManager?.ResetMix();
        matchManager?.ClearSavedMixState();
        knifeRoundManager?.CancelKnifeRound();
        matchRoundLiveManager?.StopLive();
        warmupManager?.ResetState();

        try
        {
            var oldStatePath = Path.Combine(AppContext.BaseDirectory, "match_pending.json");
            if (File.Exists(oldStatePath))
            {
                File.Delete(oldStatePath);
                Console.WriteLine("[Brics] Arquivo match_pending.json removido no reset");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Brics] Erro ao remover match_pending.json: {ex.Message}");
        }

        var demoFinalization = demoFinalizationTimeout.HasValue && matchRoundLiveManager != null
            ? matchRoundLiveManager.WaitForDemoFileFinalizationAsync(demoFinalizationTimeout.Value)
            : Task.CompletedTask;

        ScheduleMapChange(demoFinalization, demoFinalizationTimeout);
    }

    private static void ScheduleMapChange(Task demoFinalization, TimeSpan? timeout)
    {
        if (demoFinalization.IsCompleted)
        {
            Server.NextFrame(ChangeToWarmupMap);
            return;
        }

        Console.WriteLine(
            $"[Brics] Reset: aguardando a demo finalizar por ate {timeout?.TotalSeconds:F0}s antes da troca de mapa");
        _ = ChangeMapAfterDemoFinalizationAsync(demoFinalization);
    }

    private static async Task ChangeMapAfterDemoFinalizationAsync(Task demoFinalization)
    {
        await demoFinalization;
        Server.NextFrame(ChangeToWarmupMap);
    }

    private static void ChangeToWarmupMap()
    {
        Server.ExecuteCommand("game_type 1");
        Server.ExecuteCommand("game_mode 2");
        Server.ExecuteCommand($"changelevel {WarmupMap}");
        Console.WriteLine($"[Brics] Reset: voltando para mapa inicial {WarmupMap}");
    }
}
