using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Brics.Models;

namespace Brics.Managers;

public interface IMatchRoundLiveManager
{
    bool IsLive { get; }
    bool HasLiveStarted { get; }
    void StartLive(MatchApiResponse config, bool team1IsCT);
    void StopLive();
    Task WaitForDemoFileFinalizationAsync(TimeSpan timeout);
    void OnRoundStart();
    bool HandlePlayerTeamChange(CCSPlayerController player, CsTeam newTeam);
}

public class MatchRoundLiveManager : IMatchRoundLiveManager
{
    private readonly BasePlugin _plugin;
    private readonly IBeforeMatchRoundLiveManager _beforeLiveManager;
    private readonly IRankStatsManager? _rankStatsManager;
    private readonly IDemoManager? _demoManager;
    private readonly ILiveMatchStateManager? _liveMatchStateManager;
    private readonly IMatchManager? _matchManager;
    private MatchApiResponse? _matchConfig;
    private bool _team1IsCT;
    private bool _isLive;
    private int _generation;

    public bool IsLive => _isLive;
    public bool HasLiveStarted { get; private set; }

    public MatchRoundLiveManager(BasePlugin plugin, IRankStatsManager? rankStatsManager = null, IDemoManager? demoManager = null, ILiveMatchStateManager? liveMatchStateManager = null, IMatchManager? matchManager = null)
    {
        _plugin = plugin;
        _rankStatsManager = rankStatsManager;
        _demoManager = demoManager;
        _liveMatchStateManager = liveMatchStateManager;
        _matchManager = matchManager;
        _beforeLiveManager = new BeforeMatchRoundLiveManager(plugin);
    }

    public void StartLive(MatchApiResponse config, bool team1IsCT)
    {
        _matchConfig = config;
        _team1IsCT = team1IsCT;
        _isLive = true;
        HasLiveStarted = false;
        var generation = ++_generation;

        Console.WriteLine("[Brics] [Live] Preparando partida live");
        _beforeLiveManager.PrepareAndStart(config, team1IsCT, () => BeginLive(config, team1IsCT, generation));
    }

    public void StopLive()
    {
        _demoManager?.StopDemo("fim do modo live");
        _isLive = false;
        HasLiveStarted = false;
        _matchConfig = null;
        _generation++;
        Console.WriteLine("[Brics] [Live] Estado live finalizado");
    }

    public Task WaitForDemoFileFinalizationAsync(TimeSpan timeout)
    {
        return _demoManager?.WaitForFileFinalizationAsync(timeout) ?? Task.CompletedTask;
    }

    public void OnRoundStart()
    {
        if (!_isLive)
            return;

        _beforeLiveManager.OnLiveRoundStart();
        _plugin.AddTimer(1.0f, GivePistolsIfNeeded);
    }

    public bool HandlePlayerTeamChange(CCSPlayerController player, CsTeam newTeam)
    {
        // No live, a virada de lados do proprio jogo tambem dispara player_team.
        // A troca manual ja e bloqueada em jointeam/chooseteam pelo GameEventManager.
        return false;
    }

    private void BeginLive(MatchApiResponse config, bool team1IsCT, int generation)
    {
        if (!_isLive || generation != _generation)
            return;

        // A gravacao automatica comeca somente depois que o round de faca foi
        // encerrado, o lado foi escolhido e a preparacao do live terminou.
        GameplayBotManager.ConfigureNoGameplayBots("inicio do live");
        _demoManager?.StartDemo(config);
        _rankStatsManager?.StartMatch(config, team1IsCT);
        EnforceTeams();
        Server.ExecuteCommand("mp_restartgame 5");

        _plugin.AddTimer(5.2f, () =>
        {
            if (!_isLive || generation != _generation)
                return;

            _beforeLiveManager.OnLiveRoundStart();
            EnforceTeams();
        });

        _plugin.AddTimer(5.5f, () =>
        {
            if (!_isLive || generation != _generation)
                return;

            var ctName = team1IsCT ? config.Team1.Name : config.Team2.Name;
            HasLiveStarted = true;
            var serverId = _matchManager?.SelectedServerId ?? _matchManager?.GetCurrentMix()?.ServerId ?? 0;
            _liveMatchStateManager?.OnMatchLiveStarted(config, serverId, team1IsCT);
            var tName = team1IsCT ? config.Team2.Name : config.Team1.Name;

            Server.PrintToChatAll($" {ChatColors.Gold}[BRICS]{ChatColors.Default} PARTIDA AO VIVO! Boa sorte!");
            Server.PrintToChatAll($" {ChatColors.Blue}[CT]{ChatColors.Default} {ctName}  {ChatColors.Orange}[T]{ChatColors.Default} {tName}");
            Console.WriteLine("[Brics] [Live] Partida iniciada com sucesso");
        });
    }

    private void EnforceTeams()
    {
        if (_matchConfig == null)
            return;

        MatchTeamGuard.Enforce(_matchConfig, _team1IsCT, "Live");
    }

    private CsTeam GetCorrectTeam(string steamId)
    {
        if (_matchConfig == null)
            return CsTeam.None;

        if (_matchConfig.Team1.Players.ContainsKey(steamId))
            return _team1IsCT ? CsTeam.CounterTerrorist : CsTeam.Terrorist;

        if (_matchConfig.Team2.Players.ContainsKey(steamId))
            return _team1IsCT ? CsTeam.Terrorist : CsTeam.CounterTerrorist;

        return CsTeam.None;
    }

    private void GivePistolsIfNeeded()
    {
        if (!_isLive)
            return;

        foreach (var player in Utilities.GetPlayers().Where(player => player != null && player.IsValid && !player.IsBot && player.PawnIsAlive))
        {
            if (!HasOnlyKnife(player))
                continue;

            if (player.Team == CsTeam.CounterTerrorist)
                player.GiveNamedItem("weapon_hkp2000");
            else if (player.Team == CsTeam.Terrorist)
                player.GiveNamedItem("weapon_glock");
        }
    }

    private static bool HasOnlyKnife(CCSPlayerController player)
    {
        var weapons = player.PlayerPawn?.Value?.WeaponServices?.MyWeapons;
        if (weapons == null)
            return true;

        foreach (var weaponHandle in weapons)
        {
            var weapon = weaponHandle?.Value;
            var name = weapon?.DesignerName;
            if (name != null && !name.Contains("knife") && !name.Contains("bayonet"))
                return false;
        }

        return true;
    }
}
