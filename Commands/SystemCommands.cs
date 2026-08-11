using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Core.Attributes.Registration;
using CounterStrikeSharp.API.Modules.Commands;
using Brics.Managers;

namespace Brics.Commands;

/// <summary>
/// Comandos do sistema (configuração, welcome, etc.)
/// </summary>
public class SystemCommands
{
    private readonly IWelcomeManager _welcomeManager;
    private readonly Func<string> _showConfigInstructionsAction;

    public SystemCommands(IWelcomeManager welcomeManager, Func<string> showConfigInstructionsAction)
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
    /// Mostra como alterar a configuração interna do plugin.
    /// </summary>
    [ConsoleCommand("css_brics_reload", "Mostra como alterar a configuração interna do plugin")]
    [CommandHelper(whoCanExecute: CommandUsage.SERVER_ONLY)]
    public void OnReloadCommand(CCSPlayerController? player, CommandInfo commandInfo)
    {
        string resposta = _showConfigInstructionsAction();
        commandInfo.ReplyToCommand($"[Brics] {resposta}");
    }
}
