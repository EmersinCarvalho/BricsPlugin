using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Core.Attributes.Registration;
using CounterStrikeSharp.API.Modules.Commands;
using CounterStrikeSharp.API.Modules.Utils;
using Brics.Managers;

namespace Brics.Commands;

/// <summary>
/// Comandos do sistema (configuração, welcome, etc.)
/// </summary>
public class SystemCommands
{
    private readonly IWelcomeManager _welcomeManager;
    private readonly Action _showConfigInstructionsAction;

    public SystemCommands(IWelcomeManager welcomeManager, Action showConfigInstructionsAction)
    {
        _welcomeManager = welcomeManager;
        _showConfigInstructionsAction = showConfigInstructionsAction;
    }

    /// <summary>
    /// Comando para mostrar mensagem de boas-vindas
    /// </summary>
    [ConsoleCommand("css_welcome", "Mostra a mensagem de boas-vindas")]
    [CommandHelper(whoCanExecute: CommandUsage.CLIENT_ONLY)]
    public void OnWelcomeCommand(CCSPlayerController? player, CommandInfo commandInfo)
    {
        if (player == null || !player.IsValid)
            return;

        _welcomeManager.SendWelcomeMessage(player);
    }

    /// <summary>
    /// Mostra onde alterar a configuração interna do plugin.
    /// </summary>
    [ConsoleCommand("css_brics_reload", "Mostra como alterar a configuração interna do plugin")]
    [CommandHelper(whoCanExecute: CommandUsage.CLIENT_AND_SERVER)]
    public void OnReloadCommand(CCSPlayerController? player, CommandInfo commandInfo)
    {
        _showConfigInstructionsAction();
        
        string resposta = "Configuração interna: altere Cvars/BricsCvars.cs, recompile e recarregue o plugin.";
        
        if (player != null && player.IsValid)
            player.PrintToChat($" {ChatColors.Green}[Brics]{ChatColors.Default} {resposta}");
        else
            Console.WriteLine($"[Brics] {resposta}");
    }
}
