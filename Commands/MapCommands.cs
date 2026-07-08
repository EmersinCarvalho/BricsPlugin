using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Commands;
using CounterStrikeSharp.API.Modules.Utils;
using Brics.Managers;

namespace Brics.Commands;

/// <summary>
/// Gerenciador de comandos de mapa
/// </summary>
public class MapCommands
{
    private readonly BasePlugin _plugin;
    private readonly ICargoManager _cargoManager;

    public MapCommands(BasePlugin plugin, ICargoManager? cargoManager)
    {
        _plugin = plugin;
        _cargoManager = cargoManager!;
    }

    /// <summary>
    /// Processa comando de troca de mapa (!de_*)
    /// </summary>
    public HookResult OnMapCommand(CCSPlayerController? player, CommandInfo commandInfo)
    {
        // Apenas jogadores podem trocar mapas (não console)
        if (player == null || !player.IsValid || player.IsBot)
            return HookResult.Continue;

        // Verifica o cargo do jogador
        var steamId = player.SteamID.ToString();
        var cargo = _cargoManager.GetPlayerRank(steamId);

        // Verifica se tem permissão (cargos 3, 4 ou 6)
        if (!cargo.HasValue || (cargo.Value != 3 && cargo.Value != 4 && cargo.Value != 6))
        {
            player.PrintToChat($" {ChatColors.Red}[Brics]{ChatColors.Default} Você não tem permissão para trocar o mapa.");
            return HookResult.Handled;
        }

        // Extrai o nome do mapa do comando (ex: "say !de_dust2" -> "de_dust2")
        var fullCommand = commandInfo.GetCommandString;
        string mapName = "";
        
        // Remove "say " ou "say_team "
        if (fullCommand.StartsWith("say_team "))
            fullCommand = fullCommand.Substring(9).Trim();
        else if (fullCommand.StartsWith("say "))
            fullCommand = fullCommand.Substring(4).Trim();
        
        // Remove aspas e o prefixo !
        fullCommand = fullCommand.Trim('"').TrimStart('!');
        
        // O nome do mapa é o próprio comando (ex: "de_dust2")
        mapName = fullCommand;

        if (string.IsNullOrWhiteSpace(mapName) || !mapName.StartsWith("de_"))
        {
            player.PrintToChat($" {ChatColors.Red}[Brics]{ChatColors.Default} Uso: !de_nomedomapa (ex: !de_dust2, !de_mirage)");
            return HookResult.Handled;
        }

        // Monta a mensagem com tag colorida se o jogador tiver codinome
        string playerDisplay;
        if (_cargoManager.TemCodinome(cargo.Value))
        {
            var codinomeTag = _cargoManager.GetCodinomeTag(cargo.Value);
            var tagColor = _cargoManager.GetCodinomeChatColor(cargo.Value);
            playerDisplay = $"{tagColor}[{codinomeTag}]{ChatColors.Default} {player.PlayerName}";
        }
        else
        {
            playerDisplay = player.PlayerName;
        }

        // Envia mensagem para todos os jogadores
        Server.PrintToChatAll($" {ChatColors.Gold}★{ChatColors.Default} {playerDisplay} está trocando o mapa para {ChatColors.Green}{mapName}{ChatColors.Default}...");
        Console.WriteLine($"[Brics] {player.PlayerName} (Cargo {cargo.Value}) está trocando o mapa para: {mapName}");
        
        // Troca o mapa após 3 segundos
        _plugin.AddTimer(3.0f, () => 
        {
            Server.ExecuteCommand($"changelevel {mapName}");
            Console.WriteLine($"[Brics] Executando changelevel {mapName}");
        });

        return HookResult.Handled;
    }
}
