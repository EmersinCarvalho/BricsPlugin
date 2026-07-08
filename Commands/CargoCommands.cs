using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Core.Attributes.Registration;
using CounterStrikeSharp.API.Modules.Commands;
using CounterStrikeSharp.API.Modules.Utils;
using Brics.Managers;

namespace Brics.Commands;

/// <summary>
/// Comandos relacionados ao sistema de cargos
/// </summary>
public class CargoCommands
{
    private readonly ICargoManager _cargoManager;

    public CargoCommands(ICargoManager? cargoManager)
    {
        _cargoManager = cargoManager!;
    }

    /// <summary>
    /// Processa comandos de atualização de cargo via chat (!vips, !atualizar, !refresh)
    /// </summary>
    /// <returns>HookResult.Handled se o comando foi processado, HookResult.Continue caso contrário</returns>
    public HookResult ProcessUpdateChatCommand(CCSPlayerController? player, string mensagem)
    {
        // Verifica se é um comando de atualização de cargo
        if (!mensagem.Equals("!vips", StringComparison.OrdinalIgnoreCase) && 
            !mensagem.Equals("!atualizar", StringComparison.OrdinalIgnoreCase) && 
            !mensagem.Equals("!refresh", StringComparison.OrdinalIgnoreCase))
        {
            return HookResult.Continue;
        }

        // Valida o jogador
        if (player == null || !player.IsValid || _cargoManager == null)
            return HookResult.Continue;

        // Processa atualização
        player.PrintToChat($" {ChatColors.Gold}[Brics]{ChatColors.Default} Atualizando seus dados...");
        
        var steamId = player.SteamID.ToString();
        var playerName = player.PlayerName;

        // Força atualização da API e reaplica o cargo ao jogador
        Task.Run(async () =>
        {
            await _cargoManager.ForceUpdate();
            
            Server.NextFrame(() =>
            {
                if (player == null || !player.IsValid)
                    return;

                // Reaplica o cargo ao jogador
                _cargoManager.ProcessPlayerRank(player, steamId, playerName);
                
                player.PrintToChat($" {ChatColors.Green}[Brics]{ChatColors.Default} Cargo atualizado com sucesso!");
            });
        });

        return HookResult.Handled;
    }

    /// <summary>
    /// Comando para verificar o cargo de um jogador
    /// </summary>
    [ConsoleCommand("css_cargo", "Verifica seu cargo ou de outro jogador")]
    [CommandHelper(minArgs: 0, usage: "[nome_jogador]", whoCanExecute: CommandUsage.CLIENT_AND_SERVER)]
    public void OnCargoCommand(CCSPlayerController? player, CommandInfo commandInfo)
    {

        // Se não passou argumentos, verifica o próprio cargo
        if (commandInfo.ArgCount == 1)
        {
            if (player == null || !player.IsValid)
            {
                Console.WriteLine("[Brics] Este comando requer um jogador quando usado sem argumentos!");
                return;
            }

            var info = _cargoManager.GetPlayerInfo(player);
            player.PrintToChat($" {ChatColors.Gold}[Brics]{ChatColors.Default} {info}");
            return;
        }

        // Busca o jogador pelo nome
        string targetName = commandInfo.GetArg(1);
        var targetPlayer = Utilities.GetPlayers().FirstOrDefault(p => 
            p.IsValid && !p.IsBot && p.PlayerName.Contains(targetName, StringComparison.OrdinalIgnoreCase));

        if (targetPlayer == null)
        {
            RespondToCommand(player, commandInfo, $"Jogador '{targetName}' não encontrado!");
            return;
        }

        var targetInfo = _cargoManager.GetPlayerInfo(targetPlayer);
        RespondToCommand(player, commandInfo, targetInfo);
    }

    /// <summary>
    /// Comando para listar todos os jogadores online e seus cargos
    /// </summary>
    [ConsoleCommand("css_cargos", "Lista todos os jogadores e seus cargos")]
    [CommandHelper(whoCanExecute: CommandUsage.CLIENT_AND_SERVER)]
    public void OnCargosCommand(CCSPlayerController? player, CommandInfo commandInfo)
    {
        RespondToCommand(player, commandInfo, "=== Lista de Cargos Online ===");

        var players = Utilities.GetPlayers().Where(p => p.IsValid && !p.IsBot);
        int count = 0;

        foreach (var p in players)
        {
            var info = _cargoManager.GetPlayerInfo(p);
            RespondToCommand(player, commandInfo, $"[{++count}] {info}");
        }

        if (count == 0)
        {
            RespondToCommand(player, commandInfo, "Nenhum jogador online no momento.");
        }
    }

    /// <summary>
    /// Comando para forçar atualização dos cargos da API
    /// </summary>
    [ConsoleCommand("css_cargo_update", "Força atualização dos cargos da API")]
    [CommandHelper(whoCanExecute: CommandUsage.CLIENT_AND_SERVER)]
    public void OnCargoUpdateCommand(CCSPlayerController? player, CommandInfo commandInfo)
    {
        RespondToCommand(player, commandInfo, "Atualizando cargos da API...");
        
        Task.Run(async () =>
        {
            await _cargoManager.ForceUpdate();
            Server.NextFrame(() =>
            {
                RespondToCommand(player, commandInfo, "Atualização concluída!");
            });
        });
    }

    /// <summary>
    /// Comando para o jogador atualizar seu próprio cargo
    /// </summary>
    [ConsoleCommand("css_atualizar", "Atualiza seu cargo após mudanças no site")]
    [ConsoleCommand("css_refresh", "Atualiza seu cargo após mudanças no site")]
    [CommandHelper(whoCanExecute: CommandUsage.CLIENT_ONLY)]
    public void OnRefreshPlayerCommand(CCSPlayerController? player, CommandInfo commandInfo)
    {
        if (player == null || !player.IsValid)
            return;

        player.PrintToChat($" {ChatColors.Gold}[Brics]{ChatColors.Default} Atualizando seus dados...");
        
        var steamId = player.SteamID.ToString();
        var playerName = player.PlayerName;

        // Força atualização da API e reaplica o cargo ao jogador
        Task.Run(async () =>
        {
            await _cargoManager.ForceUpdate();
            
            Server.NextFrame(() =>
            {
                if (player == null || !player.IsValid)
                    return;

                // Reaplica o cargo ao jogador
                _cargoManager.ProcessPlayerRank(player, steamId, playerName);
                
                player.PrintToChat($" {ChatColors.Green}[Brics]{ChatColors.Default} Cargo atualizado com sucesso!");
            });
        });
    }

    /// <summary>
    /// Comando para testar o sistema de codinome VIP
    /// </summary>
    [ConsoleCommand("css_testvip", "Testa o sistema de codinome VIP")]
    [CommandHelper(whoCanExecute: CommandUsage.CLIENT_ONLY)]
    public void OnTestVipCommand(CCSPlayerController? player, CommandInfo commandInfo)
    {
        if (player == null || !player.IsValid)
            return;

        player.Clan = "★VIP";
        Utilities.SetStateChanged(player, "CCSPlayerController", "m_szClan");
        
        player.PrintToChat($" {ChatColors.Gold}[Brics]{ChatColors.Default} Tag {ChatColors.Blue}[★VIP]{ChatColors.Default} aplicada para teste!");
        Console.WriteLine($"[Brics] Tag ★VIP aplicada para {player.PlayerName} (teste)");
    }

    /// <summary>
    /// Comando para testar o sistema de codinome CEO
    /// </summary>
    [ConsoleCommand("css_testceo", "Testa o sistema de codinome CEO")]
    [CommandHelper(whoCanExecute: CommandUsage.CLIENT_ONLY)]
    public void OnTestCeoCommand(CCSPlayerController? player, CommandInfo commandInfo)
    {
        if (player == null || !player.IsValid)
            return;

        player.Clan = "★CEO";
        Utilities.SetStateChanged(player, "CCSPlayerController", "m_szClan");
        
        player.PrintToChat($" {ChatColors.Gold}[Brics]{ChatColors.Default} Tag {ChatColors.Red}[★CEO]{ChatColors.Default} aplicada para teste!");
        Console.WriteLine($"[Brics] Tag ★CEO aplicada para {player.PlayerName} (teste)");
    }

    /// <summary>
    /// Comando para remover o codinome
    /// </summary>
    [ConsoleCommand("css_removetag", "Remove o codinome")]
    [CommandHelper(whoCanExecute: CommandUsage.CLIENT_ONLY)]
    public void OnRemoveTagCommand(CCSPlayerController? player, CommandInfo commandInfo)
    {
        if (player == null || !player.IsValid)
            return;

        player.Clan = "";
        Utilities.SetStateChanged(player, "CCSPlayerController", "m_szClan");
        
        player.PrintToChat($" {ChatColors.Gold}[Brics]{ChatColors.Default} Codinome removido!");
        Console.WriteLine($"[Brics] Codinome removido de {player.PlayerName}");
    }

    /// <summary>
    /// Método auxiliar para responder comandos (console ou chat)
    /// </summary>
    private void RespondToCommand(CCSPlayerController? player, CommandInfo commandInfo, string message)
    {
        if (player != null && player.IsValid)
        {
            player.PrintToChat($" {ChatColors.Gold}[Brics]{ChatColors.Default} {message}");
        }
        else
        {
            commandInfo.ReplyToCommand($"[Brics] {message}");
        }
    }
}
