using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Brics.Models;

namespace Brics.Managers;

public interface IBeforeKnifeRoundManager
{
    bool IsWaitingForPlayers { get; }
    void PrepareAndStart(MatchApiResponse config, Action<MatchApiResponse> startKnifeRound);
    bool ForceStartKnifeRound();
}

public class BeforeKnifeRoundManager : IBeforeKnifeRoundManager
{
    private const int StableConnectionSeconds = 3;
    private readonly BasePlugin _plugin;
    private readonly IWarmupManager? _warmupManager;
    private readonly ILiveMatchStateManager? _liveMatchStateManager;
    private readonly IMatchManager? _matchManager;
    private int _preparationGeneration;
    private int _forcedGeneration = -1;
    private bool _isWaitingForPlayers;

    public bool IsWaitingForPlayers => _isWaitingForPlayers;

    public BeforeKnifeRoundManager(BasePlugin plugin, IWarmupManager? warmupManager = null, ILiveMatchStateManager? liveMatchStateManager = null, IMatchManager? matchManager = null)
    {
        _plugin = plugin;
        _warmupManager = warmupManager;
        _liveMatchStateManager = liveMatchStateManager;
        _matchManager = matchManager;
    }

    public void PrepareAndStart(MatchApiResponse config, Action<MatchApiResponse> startKnifeRound)
    {
        var generation = ++_preparationGeneration;
        _forcedGeneration = -1;
        _isWaitingForPlayers = true;
        Console.WriteLine("[Brics] [BeforeKnife] Preparando espera por todos os jogadores");

        GameplayBotManager.ConfigureNoGameplayBots("pre-faca");
        EndDeathmatch();
        StartWaitingWarmup();
        _liveMatchStateManager?.OnWarmupStarted(_matchManager?.GetCurrentMix(), config.MapList.FirstOrDefault());
        var requiredPlayers = GetRequiredPlayerIds(config);
        var connectedCount = CountConnectedMatchPlayers(requiredPlayers);
        Server.PrintToChatAll($" {ChatColors.Gold}[BRICS]{ChatColors.Default} Aguardando jogadores para a faca: {ChatColors.Green}{connectedCount}/{requiredPlayers.Count}{ChatColors.Default}.");

        WaitForAllPlayers(config, requiredPlayers, startKnifeRound, generation, 0, 0);
    }

    private void WaitForAllPlayers(
        MatchApiResponse config,
        HashSet<string> requiredPlayers,
        Action<MatchApiResponse> startKnifeRound,
        int generation,
        int elapsedSeconds,
        int stableSeconds)
    {
        if (generation != _preparationGeneration)
            return;

        var connectedCount = CountConnectedMatchPlayers(requiredPlayers);
        if (connectedCount >= requiredPlayers.Count || _forcedGeneration == generation)
        {
            var wasForced = _forcedGeneration == generation;
            if (!wasForced && stableSeconds < StableConnectionSeconds)
            {
                if (stableSeconds == 0)
                    Console.WriteLine($"[Brics] [BeforeKnife] Todos conectados; aguardando {StableConnectionSeconds}s de estabilidade antes da faca.");

                _plugin.AddTimer(1.0f, () =>
                    WaitForAllPlayers(config, requiredPlayers, startKnifeRound, generation, elapsedSeconds + 1, stableSeconds + 1));
                return;
            }

            _isWaitingForPlayers = false;

            Console.WriteLine($"[Brics] [BeforeKnife] Iniciando faca ({connectedCount}/{requiredPlayers.Count}, forcado={wasForced}).");
            if (!wasForced)
                Server.PrintToChatAll($" {ChatColors.Green}[BRICS]{ChatColors.Default} Todos os jogadores conectados. Iniciando round de faca...");

            Server.ExecuteCommand("mp_ignore_round_win_conditions 0");
            Server.ExecuteCommand("mp_warmup_pausetimer 0");
            Server.ExecuteCommand("mp_warmup_end");

            MovePlayersToKnifeTeams(config);
            MatchTeamGuard.Enforce(config, team1IsCT: true, "BeforeKnife");

            // Mesma espera usada pelo !rr antes de StartKnifeRound.
            _plugin.AddTimer(1.0f, () =>
            {
                if (generation != _preparationGeneration)
                    return;

                if (_forcedGeneration != generation &&
                    CountConnectedMatchPlayers(requiredPlayers) < requiredPlayers.Count)
                {
                    _isWaitingForPlayers = true;
                    StartWaitingWarmup();
        _liveMatchStateManager?.OnWarmupStarted(_matchManager?.GetCurrentMix(), config.MapList.FirstOrDefault());
                    WaitForAllPlayers(config, requiredPlayers, startKnifeRound, generation, 0, 0);
                    return;
                }

                MovePlayersToKnifeTeams(config);
                MatchTeamGuard.Enforce(config, team1IsCT: true, "BeforeKnife");
                startKnifeRound(config);
            });
            return;
        }

        if (elapsedSeconds > 0 && elapsedSeconds % 15 == 0)
        {
            Console.WriteLine($"[Brics] [BeforeKnife] Aguardando jogadores ({connectedCount}/{requiredPlayers.Count})");
            Server.PrintToChatAll($" {ChatColors.Gold}[BRICS]{ChatColors.Default} Aguardando jogadores para a faca: {ChatColors.Green}{connectedCount}/{requiredPlayers.Count}{ChatColors.Default}.");
        }

        _plugin.AddTimer(1.0f, () =>
            WaitForAllPlayers(config, requiredPlayers, startKnifeRound, generation, elapsedSeconds + 1, 0));
    }

    public bool ForceStartKnifeRound()
    {
        if (!_isWaitingForPlayers)
            return false;

        _forcedGeneration = _preparationGeneration;
        return true;
    }

    private static void StartWaitingWarmup()
    {
        GameplayBotManager.RemoveAllGameplayBots("espera da faca");
        Server.ExecuteCommand("mp_ignore_round_win_conditions 1");
        Server.ExecuteCommand("mp_warmuptime 999999");
        Server.ExecuteCommand("mp_warmup_pausetimer 1");
        Server.ExecuteCommand("mp_warmup_start");
    }

    private static HashSet<string> GetRequiredPlayerIds(MatchApiResponse config)
    {
        var requiredPlayers = new HashSet<string>(config.Team1.Players.Keys, StringComparer.Ordinal);
        requiredPlayers.UnionWith(config.Team2.Players.Keys);
        return requiredPlayers;
    }

    private static int CountConnectedMatchPlayers(HashSet<string> requiredPlayers)
    {
        return Utilities.GetPlayers()
            .Where(player => player != null && player.IsValid && !player.IsBot)
            .Where(player => player.Connected == PlayerConnectedState.Connected)
            .Select(player => player.SteamID.ToString())
            .Distinct(StringComparer.Ordinal)
            .Count(requiredPlayers.Contains);
    }

    private void EndDeathmatch()
    {
        _warmupManager?.ResetState();

        Server.ExecuteCommand("mp_warmup_pausetimer 0");
        Server.ExecuteCommand("mp_warmup_end");
        Server.ExecuteCommand("mp_unpause_match");

        Server.ExecuteCommand("mp_teammates_are_enemies 0");
        Server.ExecuteCommand("mp_randomspawn 0");
        Server.ExecuteCommand("mp_randomspawn_los 0");
        Server.ExecuteCommand("mp_dm_teammode 0");
        Server.ExecuteCommand("mp_respawn_on_death_ct 0");
        Server.ExecuteCommand("mp_respawn_on_death_t 0");
        Server.ExecuteCommand("mp_respawnwavetime_ct 0");
        Server.ExecuteCommand("mp_respawnwavetime_t 0");
        Server.ExecuteCommand("mp_respawn_immunitytime 0");
        Server.ExecuteCommand("mp_ignore_round_win_conditions 0");
    }

    private static void MovePlayersToKnifeTeams(MatchApiResponse config)
    {
        foreach (var player in Utilities.GetPlayers().Where(player => player != null && player.IsValid && !player.IsBot))
        {
            var team = GetKnifeTeam(config, player.SteamID.ToString());
            if (team != CsTeam.None && player.Team != team)
                player.ChangeTeam(team);
        }
    }

    private static CsTeam GetKnifeTeam(MatchApiResponse config, string steamId)
    {
        if (config.Team1.Players.ContainsKey(steamId))
            return CsTeam.CounterTerrorist;

        if (config.Team2.Players.ContainsKey(steamId))
            return CsTeam.Terrorist;

        return CsTeam.None;
    }
}
