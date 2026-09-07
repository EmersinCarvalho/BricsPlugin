using Brics.Managers;
using Brics.Models;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;

namespace Brics.Commands;

public sealed class FecharSalaCommands
{
    private readonly IMatchManager? _matchManager;
    private readonly ICargoManager? _cargoManager;
    private readonly RoomCloseManager? _roomCloseManager;

    public FecharSalaCommands(IMatchManager? matchManager, ICargoManager? cargoManager,
        RoomCloseManager? roomCloseManager)
    {
        _matchManager = matchManager;
        _cargoManager = cargoManager;
        _roomCloseManager = roomCloseManager;
    }

    public HookResult Process(CCSPlayerController? player, string message)
    {
        if (!message.Equals("!fecharsala", StringComparison.OrdinalIgnoreCase))
            return HookResult.Continue;
        if (player == null || !player.IsValid || player.IsBot)
            return HookResult.Handled;

        var steamId = player.SteamID;
        if (_cargoManager?.GetPlayerRank(steamId.ToString()) != 6)
        {
            player.PrintToChat($" {ChatColors.Red}[BRICS]{ChatColors.Default} Somente o maior cargo pode usar !fecharsala.");
            return HookResult.Handled;
        }

        var payload = RoomClosePayload.CaptureLoaded(_matchManager?.GetCurrentMix());
        if (payload == null || _roomCloseManager == null)
        {
            player.PrintToChat($" {ChatColors.Red}[BRICS]{ChatColors.Default} Nenhuma sala valida carregada. Use !mix para carregar a partida antes do teste.");
            return HookResult.Handled;
        }

        var notice = GetConfigurationNotice(_roomCloseManager.ConfigurationError);
        player.PrintToChat($" {ChatColors.Gold}[BRICS]{ChatColors.Default} " +
            (notice ?? $"Solicitando fechamento REAL da sala #{payload.MatchId} no site. A partida no servidor continua."));
        Console.WriteLine($"[Brics] [RoomClose] Teste !fecharsala: matchid={payload.MatchId} servidor_id={payload.ServerId} admin={steamId}");
        _ = Task.Run(() => EnqueueAsync(payload, player, steamId));
        return HookResult.Handled;
    }

    private async Task EnqueueAsync(RoomClosePayload payload, CCSPlayerController player, ulong steamId)
    {
        string message;
        try
        {
            await _roomCloseManager!.EnqueueAsync(payload);
            Console.WriteLine(await _roomCloseManager.GetStatusAsync(payload));
            var notice = GetConfigurationNotice(_roomCloseManager.ConfigurationError);
            message = notice == null
                ? $"Solicitacao registrada para sala #{payload.MatchId}. Confira a confirmacao ou erro nos logs [RoomClose] do servidor."
                : $"Sala #{payload.MatchId} preservada na fila, sem envio. {notice}";
        }
        catch (OperationCanceledException) { return; }
        catch (Exception ex)
        {
            Console.WriteLine($"[Brics] [RoomClose] Teste !fecharsala: matchid={payload.MatchId} servidor_id={payload.ServerId} codigo=OUTBOX_WRITE_FAILED tipo={ex.GetType().Name}");
            message = $"Falha ao registrar fechamento da sala #{payload.MatchId}. Confira os logs [RoomClose] e tente novamente apos corrigir a causa.";
        }

        Server.NextFrame(() =>
        {
            if (player.IsValid && player.SteamID == steamId)
                player.PrintToChat($" {ChatColors.Gold}[BRICS]{ChatColors.Default} {message}");
        });
    }

    private static string? GetConfigurationNotice(string? code) => code switch
    {
        "ROOM_CLOSE_TOKEN_MISSING_OR_INVALID" =>
            "Envio bloqueado: preencha RoomCloseApiToken em Cvars/BricsCvars.cs com o token do backend, recompile a DLL e recarregue o plugin.",
        "HTTPS_BACKEND_REQUIRED" =>
            "Envio bloqueado: configure BackendBaseUrl com a origem HTTPS do backend e recarregue o plugin.",
        _ => null
    };
}
