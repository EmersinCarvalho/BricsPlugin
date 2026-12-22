using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Brics.Managers;

namespace Brics.Commands;

public class HelpCommands
{
    private readonly ICargoManager? _cargoManager;

    public HelpCommands(ICargoManager? cargoManager)
    {
        _cargoManager = cargoManager;
    }

    public HookResult ProcessHelpCommand(CCSPlayerController? player, string mensagem)
    {
        if (!mensagem.Equals("!help", StringComparison.OrdinalIgnoreCase) &&
            !mensagem.Equals("!ajuda", StringComparison.OrdinalIgnoreCase))
        {
            return HookResult.Continue;
        }

        if (player == null || !player.IsValid)
            return HookResult.Continue;

        player.PrintToChat($" {ChatColors.Green}[BRICS]{ChatColors.Default} --- Comandos disponiveis ---");
        player.PrintToChat($" {ChatColors.Green}!falta{ChatColors.Default}       -> Ver quem ainda nao conectou");
        player.PrintToChat($" {ChatColors.Green}!atualizar{ChatColors.Default}   -> Atualizar seu cargo/vip no servidor");
        player.PrintToChat($" {ChatColors.Green}!ws{ChatColors.Default}          -> Atualizar suas skins no servidor");

        if (_cargoManager != null)
        {
            var cargoId = _cargoManager.GetPlayerRank(player.SteamID.ToString());
            if (cargoId == 3 || cargoId == 4 || cargoId == 6)
            {
                player.PrintToChat($" {ChatColors.Gold}!de_<mapa>{ChatColors.Default}   -> {ChatColors.Gold}[Admin]{ChatColors.Default} Trocar o mapa (ex: !de_dust2)");
                player.PrintToChat($" {ChatColors.Gold}!frr{ChatColors.Default}         -> {ChatColors.Gold}[Admin]{ChatColors.Default} Forcar inicio da faca sem todos os jogadores");
            }

            if (cargoId == 3 || cargoId == 6)
            {
                player.PrintToChat($" {ChatColors.Gold}!addserver <id>{ChatColors.Default} -> {ChatColors.Gold}[Admin]{ChatColors.Default} Selecionar o servidor MIX desta instancia");
            }

            if (cargoId == 6)
            {
                player.PrintToChat($" {ChatColors.Gold}!ti{ChatColors.Default}               -> {ChatColors.Gold}[Admin]{ChatColors.Default} Ver todos os comandos do cargo 6");
                player.PrintToChat($" {ChatColors.Gold}!fecharsala{ChatColors.Default}  -> {ChatColors.Gold}[Admin]{ChatColors.Default} Testar fechamento real da sala no site (partida continua)");
                player.PrintToChat($" {ChatColors.Gold}!start{ChatColors.Default}       -> {ChatColors.Gold}[Admin]{ChatColors.Default} Forcar inicio da partida");
                player.PrintToChat($" {ChatColors.Gold}!cancelar{ChatColors.Default}    -> {ChatColors.Gold}[Admin]{ChatColors.Default} Cancelar partida e voltar ao aquecimento");
                player.PrintToChat($" {ChatColors.Gold}!rr{ChatColors.Default}          -> {ChatColors.Gold}[Admin]{ChatColors.Default} Reiniciar o round de faca");
                player.PrintToChat($" {ChatColors.Gold}!pause{ChatColors.Default}       -> {ChatColors.Gold}[Admin]{ChatColors.Default} Pausar a partida");
                player.PrintToChat($" {ChatColors.Gold}!unpause{ChatColors.Default}     -> {ChatColors.Gold}[Admin]{ChatColors.Default} Retomar a partida");
            }

            if (cargoId == 3 || cargoId == 4 || cargoId == 6)
            {
                player.PrintToChat($" {ChatColors.Gold}!advertir{ChatColors.Default}    -> {ChatColors.Gold}[Admin]{ChatColors.Default} Advertir jogador");
                player.PrintToChat($" {ChatColors.Gold}!expulsar{ChatColors.Default}    -> {ChatColors.Gold}[Admin]{ChatColors.Default} Expulsar jogador");
            }
        }

        return HookResult.Handled;
    }
}
