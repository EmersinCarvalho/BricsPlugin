using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;

namespace Brics.Managers;

/// <summary>Camada exclusivamente responsavel por emitir o soundevent ja configurado.</summary>
public sealed class MvpMusicPlayer
{
    private readonly bool _diagnosticLogs;

    public MvpMusicPlayer(bool diagnosticLogs) => _diagnosticLogs = diagnosticLogs;

    public bool Play(CCSPlayerController mvp, string soundEvent, string soundPath,
        IEnumerable<CCSPlayerController> recipients)
    {
        if (string.IsNullOrWhiteSpace(soundEvent) && string.IsNullOrWhiteSpace(soundPath))
            return false;

        var pawn = mvp.PlayerPawn.Value;
        if (pawn == null || !pawn.IsValid)
            return false;

        var filter = new RecipientFilter(recipients.Where(player => player.IsValid && !player.IsBot).ToArray());
        if (filter.Count == 0)
            return false;

        try
        {
            if (IsSafeWorkshopSoundPath(soundPath))
            {
                foreach (var recipient in recipients.Where(player => player.IsValid && !player.IsBot))
                    recipient.ExecuteClientCommand($"play \"{soundPath}\"");

                Console.WriteLine($"[Brics] [MVP] Arquivo '{soundPath}' enviado para {filter.Count} jogadores.");
                return true;
            }

            // EmitSound usa o soundevent registrado no Source 2, nao um MP3 arbitrario.
            pawn.EmitSound(soundEvent, filter, 1.0f, 1.0f);
            if (_diagnosticLogs)
                Console.WriteLine($"[Brics] [MVP] Soundevent '{soundEvent}' emitido para {filter.Count} jogadores.");
            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Brics] [MVP] Nao foi possivel emitir '{soundEvent}': {ex.Message}");
            return false;
        }
    }

    private static bool IsSafeWorkshopSoundPath(string path) =>
        !string.IsNullOrWhiteSpace(path) &&
        path.StartsWith("sounds/", StringComparison.OrdinalIgnoreCase) &&
        path.EndsWith(".vsnd", StringComparison.OrdinalIgnoreCase) &&
        !path.Contains('"') && !path.Contains(';') && !path.Contains('\r') && !path.Contains('\n');
}
