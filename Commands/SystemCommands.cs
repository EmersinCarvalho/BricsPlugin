using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Core.Attributes.Registration;
using CounterStrikeSharp.API.Modules.Commands;
using CounterStrikeSharp.API.Modules.Utils;
using Brics.Managers;

namespace Brics.Commands;

/// <summary>
/// Comandos do sistema (reload, welcome, etc)
/// </summary>
public class SystemCommands
{
    private readonly IWelcomeManager _welcomeManager;
    private readonly Action _reloadConfigAction;

    public SystemCommands(IWelcomeManager welcomeManager, Action reloadConfigAction)
    {
        _welcomeManager = welcomeManager;
        _reloadConfigAction = reloadConfigAction;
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
    /// Comando para recarregar a configuração do plugin
    /// </summary>
    [ConsoleCommand("css_brics_reload", "Mostra como alterar a configuracao embutida do plugin")]
    [CommandHelper(whoCanExecute: CommandUsage.CLIENT_AND_SERVER)]
    public void OnReloadCommand(CCSPlayerController? player, CommandInfo commandInfo)
    {
        // Executa a ação de reload
        _reloadConfigAction?.Invoke();
        
        string resposta = "Configuracao embutida no plugin. Altere Cvars/BricsCvars.cs e recompile a DLL.";
        
        if (player != null && player.IsValid)
            player.PrintToChat($" {ChatColors.Green}[Brics]{ChatColors.Default} {resposta}");
        else
            Console.WriteLine($"[Brics] {resposta}");
    }
}
