using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Brics.Managers;
using Brics.Models;

namespace Brics.Commands;

public sealed class ServerSelectionCommands
{
    private readonly IMatchManager? _matchManager;
    private readonly ICargoManager? _cargoManager;
    private readonly ServerSelectionStore _store;

    public ServerSelectionCommands(IMatchManager? matchManager, ICargoManager? cargoManager, ServerSelectionStore store)
    {
        _matchManager = matchManager;
        _cargoManager = cargoManager;
        _store = store;
    }

    public HookResult Process(CCSPlayerController? player, string message)
    {
        if (!message.Equals("!addserver", StringComparison.OrdinalIgnoreCase) &&
            !message.StartsWith("!addserver ", StringComparison.OrdinalIgnoreCase))
            return HookResult.Continue;

        if (player == null || !player.IsValid)
            return HookResult.Handled;

        var cargoId = _cargoManager?.GetPlayerRank(player.SteamID.ToString());
        if (cargoId != 3 && cargoId != 6)
        {
            player.PrintToChat($" {ChatColors.Red}[Mix]{ChatColors.Default} Apenas cargos autorizados (cargo 3 ou 6) podem selecionar o servidor.");
            return HookResult.Handled;
        }

        var parts = message.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 2 || !long.TryParse(parts[1], out var serverId) || !RoomClosePayload.IsValidId(serverId))
        {
            player.PrintToChat($" {ChatColors.Yellow}[Mix]{ChatColors.Default} Uso: !addserver <numero>. Exemplo: !addserver 2");
            return HookResult.Handled;
        }

        if (_matchManager == null)
        {
            player.PrintToChat($" {ChatColors.Red}[Mix]{ChatColors.Default} Sistema MIX indisponivel.");
            return HookResult.Handled;
        }

        if (_matchManager.GetCurrentMix()?.IsStarted == true)
        {
            player.PrintToChat($" {ChatColors.Red}[Mix]{ChatColors.Default} Nao e possivel trocar o servidor durante uma partida.");
            return HookResult.Handled;
        }

        if (!_store.Save(serverId, out var error))
        {
            Console.WriteLine($"[Brics] [Server] Falha ao persistir servidor #{serverId}: {error}");
            player.PrintToChat($" {ChatColors.Red}[Mix]{ChatColors.Default} Nao foi possivel salvar a selecao do servidor.");
            return HookResult.Handled;
        }

        if (!_matchManager.SelectServer(serverId))
        {
            player.PrintToChat($" {ChatColors.Red}[Mix]{ChatColors.Default} Nao foi possivel selecionar o servidor #{serverId}.");
            return HookResult.Handled;
        }

        Server.PrintToChatAll($" {ChatColors.Gold}[Mix]{ChatColors.Default} {player.PlayerName} selecionou o servidor {ChatColors.Green}#{serverId}{ChatColors.Default}.");
        Console.WriteLine($"[Brics] [Server] Servidor #{serverId} selecionado e salvo em {_store.FilePath}");
        return HookResult.Handled;
    }
}
