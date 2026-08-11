using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Brics.Managers;

namespace Brics.Commands;

/// <summary>
/// Comandos reservados ao maior cargo. Eles nao sao exibidos no !help.
/// </summary>
public class RestrictedUtilityCommands
{
    private const int HighestRankId = 6;

    private readonly ICargoManager? _cargoManager;
    private readonly IMatchManager? _matchManager;

    public RestrictedUtilityCommands(ICargoManager? cargoManager, IMatchManager? matchManager)
    {
        _cargoManager = cargoManager;
        _matchManager = matchManager;
    }

    public HookResult Process(CCSPlayerController? player, string message)
    {
        var command = message.ToLowerInvariant();
        if (command != "!noclipon" && command != "!noclipoff" && command != "!botaddtr" && command != "!botaddct")
            return HookResult.Continue;

        if (player == null || !player.IsValid || player.IsBot)
            return HookResult.Handled;

        if (!HasHighestRank(player))
        {
            player.PrintToChat($" {ChatColors.Red}[BRICS]{ChatColors.Default} Somente o maior cargo pode usar este comando.");
            return HookResult.Handled;
        }

        if (command == "!noclipon")
            return SetNoclip(player, enabled: true);

        if (command == "!noclipoff")
            return SetNoclip(player, enabled: false);

        return AddBot(player, command == "!botaddtr" ? "T" : "CT");
    }

    private bool HasHighestRank(CCSPlayerController player)
    {
        return _cargoManager?.GetPlayerRank(player.SteamID.ToString()) == HighestRankId;
    }

    private static HookResult SetNoclip(CCSPlayerController player, bool enabled)
    {
        var pawn = player.PlayerPawn?.Value;
        if (pawn == null || !pawn.IsValid || !player.PawnIsAlive)
        {
            player.PrintToChat($" {ChatColors.Red}[BRICS]{ChatColors.Default} Voce precisa estar vivo para alterar o noclip.");
            return HookResult.Handled;
        }

        var moveType = enabled ? MoveType_t.MOVETYPE_NOCLIP : MoveType_t.MOVETYPE_WALK;
        pawn.MoveType = moveType;
        pawn.ActualMoveType = moveType;
        Utilities.SetStateChanged(pawn, "CBaseEntity", "m_MoveType");
        Utilities.SetStateChanged(pawn, "CBaseEntity", "m_nActualMoveType");

        var state = enabled ? "ativado" : "desativado";
        player.PrintToChat($" {ChatColors.Green}[BRICS]{ChatColors.Default} Noclip {state}.");
        Console.WriteLine($"[Brics] [Restrito] Noclip {state} por {player.PlayerName}");
        return HookResult.Handled;
    }

    private HookResult AddBot(CCSPlayerController player, string team)
    {
        if (_matchManager?.GetCurrentMix() == null)
        {
            player.PrintToChat($" {ChatColors.Red}[BRICS]{ChatColors.Default} Nenhuma partida esta carregada.");
            return HookResult.Handled;
        }

        Server.ExecuteCommand(team == "T" ? "bot_add_t" : "bot_add_ct");
        Server.PrintToChatAll($" {ChatColors.Gold}[BRICS]{ChatColors.Default} {player.PlayerName} adicionou 1 bot ao time {team}.");
        Console.WriteLine($"[Brics] [Restrito] {player.PlayerName} adicionou 1 bot ao time {team}");
        return HookResult.Handled;
    }
}
