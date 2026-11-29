using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Timers;
using CounterStrikeSharp.API.Modules.Utils;
using Brics.Models;

namespace Brics.Managers;

/// <summary>
/// Coordena o cache e a reproducao. Nenhuma chamada HTTP e feita no evento round_mvp.
/// </summary>
public sealed class MvpMusicModule : IMvpMusicRoundHandler, IDisposable
{
    private readonly BasePlugin _plugin;
    private readonly BricsConfig _config;
    private readonly ICargoManager? _cargoManager;
    private readonly CancellationTokenSource _stop = new();
    private readonly IMvpMusicApiClient _apiClient;
    private readonly MvpMusicService _service;
    private readonly MvpMusicPlayer _player;
    private readonly bool _syncConfigured;
    private readonly CounterStrikeSharp.API.Modules.Timers.Timer? _refreshTimer;
    private int _roundSequence;
    private int _lastPlayedRound = -1;
    private ulong _lastPlayedSteamId;

    public MvpMusicModule(BasePlugin plugin, BricsConfig config, ICargoManager? cargoManager = null)
    {
        _plugin = plugin;
        _config = config;
        _cargoManager = cargoManager;
        _apiClient = new MvpMusicApiClient(config.BackendBaseUrl, config.MatchApiToken, config.MvpMusicDiagnosticLogs);
        _service = new MvpMusicService(_apiClient, new MvpMusicCache(), _stop.Token);
        _player = new MvpMusicPlayer(config.MvpMusicDiagnosticLogs);

        _syncConfigured = config.MvpMusicEnabled && !string.IsNullOrWhiteSpace(config.BackendBaseUrl);
        if (_syncConfigured)
        {
            _refreshTimer = _plugin.AddTimer(config.MvpMusicRefreshIntervalSeconds, RefreshConnectedPlayers,
                TimerFlags.REPEAT);
        }
    }

    public void OnPlayerConnected(CCSPlayerController player)
    {
        if (!_syncConfigured || player.IsBot || !player.IsValid)
            return;

        _ = _service.RefreshPlayerAsync(player.SteamID.ToString());
    }

    public void OnRoundStart()
    {
        unchecked { _roundSequence++; }
    }

    public HookResult OnRoundMvp(EventRoundMvp @event)
    {
        if (!_config.MvpMusicEnabled)
            return HookResult.Continue;

        var mvp = @event.Userid;
        if (mvp == null || !mvp.IsValid || mvp.IsBot)
            return HookResult.Continue;

        var steamId = mvp.SteamID;
        if (_lastPlayedRound == _roundSequence && _lastPlayedSteamId == steamId)
            return HookResult.Continue;

        if (!_service.TryGetPlayablePreference(steamId.ToString(), out var preference))
        {
            if (!_config.MvpMusicKeepDefaultWhenNoSelection)
                @event.Nomusic = 1;
            if (_config.MvpMusicDiagnosticLogs)
                Console.WriteLine($"[Brics] [MVP] Sem musica reproduzivel em cache para {mvp.PlayerName} ({steamId}).");
            return HookResult.Continue;
        }

        _lastPlayedRound = _roundSequence;
        _lastPlayedSteamId = steamId;

        // O evento oficial confirma o MVP. Opcionalmente pede ao jogo para nao tocar
        // a musica padrao antes de emitir o soundevent customizado.
        if (_config.MvpMusicSuppressDefaultMusic)
            @event.Nomusic = 1;

        var recipients = Utilities.GetPlayers().Where(player => player.IsValid && !player.IsBot).ToArray();
        _plugin.AddTimer(0.1f, () => _player.Play(mvp, preference.SoundEvent, preference.SoundPath, recipients));

        if (_config.MvpMusicChatMessages)
            Server.PrintToChatAll($" {ChatColors.Gold}[MVP]{ChatColors.Default} {mvp.PlayerName}: {preference.DisplayName}");

        return HookResult.Continue;
    }

    public HookResult ProcessChatCommand(CCSPlayerController player, string message)
    {
        if (message.Equals("!mvptest", StringComparison.OrdinalIgnoreCase))
            return ProcessTestCommand(player);

        if (!message.Equals("!mvp", StringComparison.OrdinalIgnoreCase))
            return HookResult.Continue;

        if (!_config.MvpMusicEnabled)
        {
            player.PrintToChat($" {ChatColors.Gold}[MVP]{ChatColors.Default} O sistema de musicas MVP esta desativado.");
            return HookResult.Handled;
        }

        MvpMusicPreference? preference = _service.GetCachedPreference(player.SteamID.ToString());
        if (preference?.IsPlayable == true)
            player.PrintToChat($" {ChatColors.Gold}[MVP]{ChatColors.Default} Musica atual: {preference.DisplayName}");
        else
            player.PrintToChat($" {ChatColors.Gold}[MVP]{ChatColors.Default} Voce ainda nao selecionou uma musica MVP.");

        if (!string.IsNullOrWhiteSpace(_config.MvpMusicPageUrl))
            player.PrintToChat($" {ChatColors.Gold}[MVP]{ChatColors.Default} Para alterar, acesse: {_config.MvpMusicPageUrl}");
        else
            player.PrintToChat($" {ChatColors.Gold}[MVP]{ChatColors.Default} Para alterar, acesse a secao Musicas MVP no nosso site.");

        return HookResult.Handled;
    }

    private HookResult ProcessTestCommand(CCSPlayerController player)
    {
        if (!_config.MvpMusicEnabled)
        {
            player.PrintToChat($" {ChatColors.Gold}[MVP]{ChatColors.Default} O sistema de musicas MVP esta desativado.");
            return HookResult.Handled;
        }

        if (!player.IsValid || player.IsBot)
            return HookResult.Handled;

        // O cargo TI usa o mesmo nivel de permissao dos comandos !ti: ID 6.
        if (_cargoManager?.GetPlayerRank(player.SteamID.ToString()) != 6)
        {
            player.PrintToChat($" {ChatColors.Red}[MVP]{ChatColors.Default} Apenas o cargo TI pode testar a musica MVP.");
            return HookResult.Handled;
        }

        var steamId = player.SteamID.ToString();
        player.PrintToChat($" {ChatColors.Gold}[MVP]{ChatColors.Default} Sincronizando sua musica para teste...");
        _ = RefreshAndPlayTestAsync(player, steamId);
        return HookResult.Handled;
    }

    private async Task RefreshAndPlayTestAsync(CCSPlayerController player, string steamId)
    {
        if (_syncConfigured)
            await _service.RefreshPlayerAsync(steamId);

        // A consulta HTTP termina fora da thread do jogo. Voltar no proximo
        // frame evita chamar APIs do CS2 diretamente da continuacao async.
        Server.NextFrame(() =>
        {
            if (!player.IsValid)
                return;

            if (!_service.TryGetPlayablePreference(steamId, out var preference))
            {
                player.PrintToChat($" {ChatColors.Gold}[MVP]{ChatColors.Default} Nenhuma musica pronta para teste. Verifique sua selecao no site.");
                return;
            }

            Console.WriteLine($"[Brics] [MVP] Teste: SteamID={steamId}, musica='{preference.MusicId}', soundPath='{preference.SoundPath}', soundEvent='{preference.SoundEvent}'.");
            player.PrintToChat($" {ChatColors.Gold}[MVP]{ChatColors.Default} Testando sua musica: {preference.DisplayName}");

            var recipients = Utilities.GetPlayers()
                .Where(recipient => recipient.IsValid && !recipient.IsBot)
                .ToArray();

            if (!_player.Play(player, preference.SoundEvent, preference.SoundPath, recipients))
                player.PrintToChat($" {ChatColors.Red}[MVP]{ChatColors.Default} Nao foi possivel iniciar o teste da musica.");
        });
    }

    private void RefreshConnectedPlayers()
    {
        if (_stop.IsCancellationRequested)
            return;

        var ids = Utilities.GetPlayers()
            .Where(player => player.IsValid && !player.IsBot)
            .Select(player => player.SteamID.ToString())
            .ToArray();
        _ = _service.RefreshPlayersAsync(ids);
    }

    public void Dispose()
    {
        _stop.Cancel();
        _refreshTimer?.Kill();
        (_apiClient as IDisposable)?.Dispose();
        _stop.Dispose();
    }
}
