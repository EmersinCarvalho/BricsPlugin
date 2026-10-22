using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Brics.Managers;

namespace Brics.Commands;

public class StartCommands
{
    private readonly IMatchManager? _matchManager;
    private readonly ICargoManager? _cargoManager;

    public StartCommands(IMatchManager? matchManager, ICargoManager? cargoManager)
    {
        _matchManager = matchManager;
        _cargoManager = cargoManager;
    }

    public HookResult ProcessStartCommand(CCSPlayerController? player, string mensagem)
    {
        var isStartCommand = mensagem.Equals("!start", StringComparison.OrdinalIgnoreCase);
        var isAutomaticTestCommand = mensagem.Equals("!testauto", StringComparison.OrdinalIgnoreCase);
        if (!isStartCommand && !isAutomaticTestCommand)
            return HookResult.Continue;

        if (player == null || !player.IsValid)
            return HookResult.Continue;

        if (_matchManager == null)
        {
            player.PrintToChat($" {ChatColors.Red}[Mix]{ChatColors.Default} Sistema MIX nao esta configurado no servidor!");
            return HookResult.Handled;
        }

        if (_cargoManager != null)
        {
            var cargoId = _cargoManager.GetPlayerRank(player.SteamID.ToString());
            if (cargoId == null || cargoId != 6)
            {
                player.PrintToChat($" {ChatColors.Red}[Mix]{ChatColors.Default} Apenas administradores podem usar este comando!");
                return HookResult.Handled;
            }
        }

        var currentMix = _matchManager.GetCurrentMix();
        if (currentMix == null)
        {
            player.PrintToChat($" {ChatColors.Red}[Mix]{ChatColors.Default} Nenhum MIX em andamento!");
            return HookResult.Handled;
        }

        if (currentMix.IsStarted)
        {
            player.PrintToChat($" {ChatColors.Yellow}[Mix]{ChatColors.Default} A partida ja foi iniciada!");
            return HookResult.Handled;
        }

        if (isAutomaticTestCommand)
        {
            if (!_matchManager.TryStartAutomaticTest(player.SteamID.ToString()))
            {
                player.PrintToChat($" {ChatColors.Yellow}[Mix]{ChatColors.Default} O inicio automatico ja esta em preparacao.");
                return HookResult.Handled;
            }

            Server.PrintToChatAll($" {ChatColors.Gold}[Mix]{ChatColors.Default} Administrador {player.PlayerName} iniciou o teste solo do inicio automatico!");
            player.PrintToChat($" {ChatColors.Green}[Mix]{ChatColors.Default} Aguarde 3 segundos; o fluxo automatico sera executado sem exigir 10 jogadores.");
            return HookResult.Handled;
        }

        Server.PrintToChatAll($" {ChatColors.Gold}[Mix]{ChatColors.Default} Administrador {player.PlayerName} forcou o inicio da partida!");
        Server.NextFrame(() =>
        {
            _ = _matchManager.ForceStartMatch();
        });

        return HookResult.Handled;
    }
}
