using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Commands;
using Brics.Managers;

namespace Brics.Commands;

public class ChatCommandRouter
{
    private readonly ISkinManager? _skinManager;
    private readonly MapCommands? _mapCommands;
    private readonly CargoCommands? _cargoCommands;
    private readonly ServerSelectionCommands? _serverSelectionCommands;
    private readonly TiCommands? _tiCommands;
    private readonly FaltaCommands? _faltaCommands;
    private readonly StartCommands? _startCommands;
    private readonly HelpCommands? _helpCommands;
    private readonly CancelarCommands? _cancelarCommands;
    private readonly RrCommands? _rrCommands;
    private readonly FrrCommands? _frrCommands;
    private readonly PauseCommands? _pauseCommands;
    private readonly SideChoiceCommands? _sideChoiceCommands;
    private readonly PlayerDisciplineCommands? _playerDisciplineCommands;
    private readonly RestrictedUtilityCommands? _restrictedUtilityCommands;
    private readonly IChatManager? _chatManager;
    private readonly FecharSalaCommands? _fecharSalaCommands;
    private readonly MvpMusicModule? _mvpMusicModule;

    public ChatCommandRouter(
        ISkinManager? skinManager,
        MapCommands? mapCommands,
        CargoCommands? cargoCommands,
        ServerSelectionCommands? serverSelectionCommands,
        TiCommands? tiCommands,
        FaltaCommands? faltaCommands,
        StartCommands? startCommands,
        HelpCommands? helpCommands,
        CancelarCommands? cancelarCommands,
        RrCommands? rrCommands,
        FrrCommands? frrCommands,
        PauseCommands? pauseCommands,
        SideChoiceCommands? sideChoiceCommands,
        PlayerDisciplineCommands? playerDisciplineCommands,
        RestrictedUtilityCommands? restrictedUtilityCommands,
        IChatManager? chatManager,
        FecharSalaCommands? fecharSalaCommands = null,
        MvpMusicModule? mvpMusicModule = null)
    {
        _skinManager = skinManager;
        _mapCommands = mapCommands;
        _cargoCommands = cargoCommands;
        _serverSelectionCommands = serverSelectionCommands;
        _tiCommands = tiCommands;
        _faltaCommands = faltaCommands;
        _startCommands = startCommands;
        _helpCommands = helpCommands;
        _cancelarCommands = cancelarCommands;
        _rrCommands = rrCommands;
        _frrCommands = frrCommands;
        _pauseCommands = pauseCommands;
        _sideChoiceCommands = sideChoiceCommands;
        _playerDisciplineCommands = playerDisciplineCommands;
        _restrictedUtilityCommands = restrictedUtilityCommands;
        _chatManager = chatManager;
        _fecharSalaCommands = fecharSalaCommands;
        _mvpMusicModule = mvpMusicModule;
    }

    public HookResult Process(CCSPlayerController player, CommandInfo commandInfo, bool isTeamChat)
    {
        if (_skinManager != null)
        {
            var skinResult = _skinManager.OnSkinCommand(player, commandInfo);
            if (skinResult == HookResult.Handled)
                return skinResult;
        }

        var mensagem = NormalizeMessage(commandInfo.GetCommandString);

        var mvpResult = _mvpMusicModule?.ProcessChatCommand(player, mensagem) ?? HookResult.Continue;
        if (mvpResult == HookResult.Handled)
            return mvpResult;

        if (mensagem.StartsWith("!de_"))
            return _mapCommands?.OnMapCommand(player, commandInfo) ?? HookResult.Continue;

        var cargoResult = _cargoCommands?.ProcessUpdateChatCommand(player, mensagem) ?? HookResult.Continue;
        if (cargoResult == HookResult.Handled)
            return cargoResult;

        var serverSelectionResult = _serverSelectionCommands?.Process(player, mensagem) ?? HookResult.Continue;
        if (serverSelectionResult == HookResult.Handled)
            return serverSelectionResult;

        var tiResult = _tiCommands?.Process(player, mensagem) ?? HookResult.Continue;
        if (tiResult == HookResult.Handled)
            return tiResult;

        var faltaResult = _faltaCommands?.ProcessFaltaCommand(player, mensagem) ?? HookResult.Continue;
        if (faltaResult == HookResult.Handled)
            return faltaResult;

        var startResult = _startCommands?.ProcessStartCommand(player, mensagem) ?? HookResult.Continue;
        if (startResult == HookResult.Handled)
            return startResult;

        var helpResult = _helpCommands?.ProcessHelpCommand(player, mensagem) ?? HookResult.Continue;
        if (helpResult == HookResult.Handled)
            return helpResult;

        var cancelarResult = _cancelarCommands?.ProcessCancelarCommand(player, mensagem) ?? HookResult.Continue;
        if (cancelarResult == HookResult.Handled)
            return cancelarResult;

        var fecharSalaResult = _fecharSalaCommands?.Process(player, mensagem) ?? HookResult.Continue;
        if (fecharSalaResult == HookResult.Handled)
            return fecharSalaResult;

        var rrResult = _rrCommands?.ProcessRrCommand(player, mensagem) ?? HookResult.Continue;
        if (rrResult == HookResult.Handled)
            return rrResult;

        var frrResult = _frrCommands?.ProcessFrrCommand(player, mensagem) ?? HookResult.Continue;
        if (frrResult == HookResult.Handled)
            return frrResult;

        var pauseResult = _pauseCommands?.ProcessPauseCommand(player, mensagem) ?? HookResult.Continue;
        if (pauseResult == HookResult.Handled)
            return pauseResult;

        var sideChoiceResult = _sideChoiceCommands?.ProcessSideChoiceCommand(player, mensagem) ?? HookResult.Continue;
        if (sideChoiceResult == HookResult.Handled)
            return sideChoiceResult;

        var disciplineResult = _playerDisciplineCommands?.Process(player, mensagem) ?? HookResult.Continue;
        if (disciplineResult == HookResult.Handled)
            return disciplineResult;

        var restrictedUtilityResult = _restrictedUtilityCommands?.Process(player, mensagem) ?? HookResult.Continue;
        if (restrictedUtilityResult == HookResult.Handled)
            return restrictedUtilityResult;

        if (_chatManager != null)
            return _chatManager.ProcessChatMessage(player, mensagem, isTeamChat)
                ? HookResult.Handled
                : HookResult.Continue;

        return HookResult.Continue;
    }

    private static string NormalizeMessage(string mensagem)
    {
        if (mensagem.StartsWith("say_team "))
            mensagem = mensagem.Substring(9).Trim();
        else if (mensagem.StartsWith("say "))
            mensagem = mensagem.Substring(4).Trim();

        return mensagem.Trim().Trim('"').Trim();
    }
}
