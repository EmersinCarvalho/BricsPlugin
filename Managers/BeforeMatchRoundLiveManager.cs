using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Brics.Models;

namespace Brics.Managers;

public interface IBeforeMatchRoundLiveManager
{
    void PrepareAndStart(MatchApiResponse config, bool team1IsCT, Action startLiveRound);
    void OnLiveRoundStart();
}

public class BeforeMatchRoundLiveManager : IBeforeMatchRoundLiveManager
{
    private readonly BasePlugin _plugin;

    public BeforeMatchRoundLiveManager(BasePlugin plugin)
    {
        _plugin = plugin;
    }

    public void PrepareAndStart(MatchApiResponse config, bool team1IsCT, Action startLiveRound)
    {
        Console.WriteLine("[Brics] [BeforeLive] Limpando faca antes do live");

        StopKnifeState();
        ApplyLiveSettings(config);
        MoveMatchPlayersToLiveTeams(config, team1IsCT);
        MatchTeamGuard.Enforce(config, team1IsCT, "BeforeLive");

        _plugin.AddTimer(0.3f, () =>
        {
            StopKnifeState();
            MoveMatchPlayersToLiveTeams(config, team1IsCT);
            MatchTeamGuard.Enforce(config, team1IsCT, "BeforeLive");
            ApplyLiveSettings(config);
        });

        _plugin.AddTimer(0.8f, () =>
        {
            StopKnifeState();
            MoveMatchPlayersToLiveTeams(config, team1IsCT);
            MatchTeamGuard.Enforce(config, team1IsCT, "BeforeLive");
            ApplyLiveSettings(config);
            startLiveRound();
        });
    }

    public void OnLiveRoundStart()
    {
        ApplyCoreLiveSettings();
        _plugin.AddTimer(0.5f, EnsureC4Carrier);
    }

    private void StopKnifeState()
    {
        Server.ExecuteCommand("mp_warmup_pausetimer 0");
        Server.ExecuteCommand("mp_warmup_end");
        Server.ExecuteCommand("mp_unpause_match");

        Server.ExecuteCommand("mp_teammates_are_enemies 0");
        Server.ExecuteCommand("mp_randomspawn 0");
        Server.ExecuteCommand("mp_randomspawn_los 0");
        Server.ExecuteCommand("mp_dm_teammode 0");
        Server.ExecuteCommand("mp_respawn_on_death_ct 0");
        Server.ExecuteCommand("mp_respawn_on_death_t 0");
        Server.ExecuteCommand("mp_ignore_round_win_conditions 0");
    }

    private void ApplyLiveSettings(MatchApiResponse config)
    {
        foreach (var cvar in config.Cvars)
        {
            Server.ExecuteCommand($"{cvar.Key} \"{cvar.Value}\"");
            Console.WriteLine($"[Brics] [BeforeLive] API CVAR: {cvar.Key} = {cvar.Value}");
        }

        ApplyCoreLiveSettings();
    }

    private static void ApplyCoreLiveSettings()
    {
        Server.ExecuteCommand("mp_give_player_c4 1");
        Server.ExecuteCommand("mp_anyone_can_pickup_c4 0");
        Server.ExecuteCommand("mp_plant_c4_anywhere 0");
        Server.ExecuteCommand("mp_c4timer 40");
        Server.ExecuteCommand("mp_defuser_allocation 0");

        Server.ExecuteCommand("mp_ct_default_primary \"\"");
        Server.ExecuteCommand("mp_ct_default_secondary \"weapon_hkp2000\"");
        Server.ExecuteCommand("mp_t_default_primary \"\"");
        Server.ExecuteCommand("mp_t_default_secondary \"weapon_glock\"");

        Server.ExecuteCommand("mp_roundtime 1.92");
        Server.ExecuteCommand("mp_roundtime_defuse 1.92");
        Server.ExecuteCommand("mp_roundtime_hostage 1.92");
        Server.ExecuteCommand("mp_freezetime 15");
        Server.ExecuteCommand("mp_maxmoney 16000");
        Server.ExecuteCommand("mp_startmoney 800");
        Server.ExecuteCommand("mp_weapons_allow_typecount 5");
        Server.ExecuteCommand("mp_afterroundmoney 0");
        Server.ExecuteCommand("mp_playercashawards 1");
        Server.ExecuteCommand("mp_teamcashawards 1");

        Server.ExecuteCommand("mp_buytime 20");
        Server.ExecuteCommand("mp_buy_anywhere 0");
        Server.ExecuteCommand("mp_buy_during_immunity 0");
        Server.ExecuteCommand("sv_buy_status_override 0");
        Server.ExecuteCommand("mp_items_prohibited \"\"");
        Server.ExecuteCommand("mp_weapons_allow_map_placed 1");

        Server.ExecuteCommand("mp_free_armor 0");
        Server.ExecuteCommand("mp_friendlyfire 0");
        Server.ExecuteCommand("mp_autoteambalance 0");
        Server.ExecuteCommand("mp_limitteams 0");
        Server.ExecuteCommand("mp_autokick 0");
        Server.ExecuteCommand("mp_tkpunish 0");
    }

    private void MoveMatchPlayersToLiveTeams(MatchApiResponse config, bool team1IsCT)
    {
        foreach (var player in GetMatchPlayers(config))
        {
            var team = GetLiveTeam(config, team1IsCT, player.SteamID.ToString());
            if (team != CsTeam.None && player.Team != team)
                player.ChangeTeam(team);
        }
    }

    private void EnsureC4Carrier()
    {
        var terrorists = Utilities.GetPlayers()
            .Where(player => player != null && player.IsValid && !player.IsBot && player.Team == CsTeam.Terrorist)
            .ToList();

        if (terrorists.Any(PlayerHasC4))
            return;

        var carrier = terrorists.FirstOrDefault(player => player.PawnIsAlive);
        if (carrier == null)
            return;

        carrier.GiveNamedItem("weapon_c4");
        Console.WriteLine($"[Brics] [BeforeLive] C4 entregue para {carrier.PlayerName}");
    }

    private static IEnumerable<CCSPlayerController> GetMatchPlayers(MatchApiResponse config)
    {
        return Utilities.GetPlayers()
            .Where(player => player != null && player.IsValid && !player.IsBot)
            .Where(player =>
            {
                var steamId = player.SteamID.ToString();
                return config.Team1.Players.ContainsKey(steamId) || config.Team2.Players.ContainsKey(steamId);
            });
    }

    private static CsTeam GetLiveTeam(MatchApiResponse config, bool team1IsCT, string steamId)
    {
        if (config.Team1.Players.ContainsKey(steamId))
            return team1IsCT ? CsTeam.CounterTerrorist : CsTeam.Terrorist;

        if (config.Team2.Players.ContainsKey(steamId))
            return team1IsCT ? CsTeam.Terrorist : CsTeam.CounterTerrorist;

        return CsTeam.None;
    }

    private static bool PlayerHasC4(CCSPlayerController player)
    {
        var weapons = player.PlayerPawn?.Value?.WeaponServices?.MyWeapons;
        if (weapons == null)
            return false;

        foreach (var weaponHandle in weapons)
        {
            var weapon = weaponHandle?.Value;
            if (weapon?.DesignerName?.Contains("c4", StringComparison.OrdinalIgnoreCase) == true)
                return true;
        }

        return false;
    }
}
