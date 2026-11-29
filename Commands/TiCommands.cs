using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Brics.Managers;

namespace Brics.Commands;

/// <summary>
/// Mostra o painel de comandos exclusivos do cargo 6.
/// </summary>
public sealed class TiCommands
{
    private readonly ICargoManager? _cargoManager;

    public TiCommands(ICargoManager? cargoManager)
    {
        _cargoManager = cargoManager;
    }

    public HookResult Process(CCSPlayerController? player, string message)
    {
        if (!message.Equals("!ti", StringComparison.OrdinalIgnoreCase))
            return HookResult.Continue;

        if (player == null || !player.IsValid)
            return HookResult.Handled;

        if (_cargoManager?.GetPlayerRank(player.SteamID.ToString()) != 6)
        {
            player.PrintToChat($" {ChatColors.Red}[BRICS]{ChatColors.Default} Apenas o cargo mais alto pode usar este comando.");
            return HookResult.Handled;
        }

        player.PrintToChat($" {ChatColors.Gold}[BRICS]{ChatColors.Default} --- Comandos do cargo 6 ---");
        player.PrintToChat($" {ChatColors.Gold}!addserver <id>{ChatColors.Default} -> Selecionar servidor MIX");
        player.PrintToChat($" {ChatColors.Gold}!start{ChatColors.Default} -> Forcar inicio da partida");
        player.PrintToChat($" {ChatColors.Gold}!testauto{ChatColors.Default} -> Testar sozinho o inicio automatico de 10 jogadores");
        player.PrintToChat($" {ChatColors.Gold}!cancelar{ChatColors.Default} -> Cancelar partida e voltar ao aquecimento");
        player.PrintToChat($" {ChatColors.Gold}!frr{ChatColors.Default} -> Forcar inicio da faca");
        player.PrintToChat($" {ChatColors.Gold}!rr{ChatColors.Default} -> Reiniciar round de faca");
        player.PrintToChat($" {ChatColors.Gold}!pause / !unpause{ChatColors.Default} -> Pausar ou retomar partida");
        player.PrintToChat($" {ChatColors.Gold}!fecharsala{ChatColors.Default} -> Testar encerramento da sala");
        player.PrintToChat($" {ChatColors.Gold}!mvptest{ChatColors.Default} -> Testar musica MVP para todos os jogadores");
        player.PrintToChat($" {ChatColors.Gold}!de_<mapa>{ChatColors.Default} -> Trocar mapa");
        player.PrintToChat($" {ChatColors.Gold}!advertir / !expulsar{ChatColors.Default} -> Moderar jogador");
        return HookResult.Handled;
    }
}
