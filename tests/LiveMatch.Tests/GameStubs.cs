// Minimal CS2 host stubs to exercise real RankStatsManager, LiveMatchStateManager,
// LiveMatchApiClient, GameEventManager, PauseCommands, and CancelarCommands.
using System.Collections.Concurrent;
using Brics.Models;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;

namespace CounterStrikeSharp.API
{
    public static class Server
    {
        public static ConcurrentQueue<Action> Frames { get; } = new();
        public static List<string> Commands { get; } = new();
        public static List<string> ChatMessages { get; } = new();
        public static void ExecuteCommand(string command) => Commands.Add(command);
        public static void NextFrame(Action action) => Frames.Enqueue(action);
        public static void PrintToChatAll(string message) => ChatMessages.Add(message);
        public static void DrainFrames() { while (Frames.TryDequeue(out var frame)) frame(); }
    }

    public static class Utilities
    {
        public static List<CCSPlayerController> Players { get; set; } = new();
        public static List<CCSPlayerController> GetPlayers() => Players.ToList();
        public static IEnumerable<T> FindAllEntitiesByDesignerName<T>(string _) => Array.Empty<T>();
    }
}

namespace CounterStrikeSharp.API.Core
{
    public enum HookResult { Continue, Handled }

    public enum PlayerConnectedState
    {
        Disconnected = 0,
        Connecting = 1,
        Connected = 2
    }

    public class BasePlugin
    {
        public List<Action> Timers { get; } = new();
        public CounterStrikeSharp.API.Modules.Timers.Timer AddTimer(float _, Action action, CounterStrikeSharp.API.Modules.Timers.TimerFlags __ = 0)
        {
            Timers.Add(action);
            return new CounterStrikeSharp.API.Modules.Timers.Timer();
        }
    }

    public class CCSPlayerController
    {
        public bool IsValid { get; set; } = true;
        public bool IsBot { get; set; }
        public bool PawnIsAlive { get; set; } = true;
        public PlayerConnectedState Connected { get; set; } = PlayerConnectedState.Connected;
        public CsTeam Team { get; set; } = CsTeam.CounterTerrorist;
        public ulong SteamID { get; set; } = 76561198000000001;
        public string PlayerName { get; set; } = "Teste";
        public List<string> Messages { get; } = new();
        public void PrintToChat(string message) => Messages.Add(message);
        public void ChangeTeam(CsTeam team) => Team = team;
    }

    public class CCSTeam
    {
        public bool IsValid { get; set; } = true;
        public int TeamNum { get; set; }
        public int Score { get; set; }
    }

    public class CCSGameRulesProxy
    {
        public CCSGameRules? GameRules { get; set; }
    }

    public class CCSGameRules
    {
        public bool MatchWaitingForResume { get; set; }
    }

    public class GameEventInfo { }
    public class EventRoundEnd { public int Winner { get; init; } = 2; }
    public class EventRoundMvp { public CCSPlayerController? Userid { get; init; } }
    public class EventItemPurchase { }
    public class EventPlayerDeath
    {
        public CCSPlayerController? Userid { get; init; }
        public CCSPlayerController? Attacker { get; init; }
        public CCSPlayerController? Assister { get; init; }
        public bool Headshot { get; init; }
    }
    public class EventPlayerHurt
    {
        public CCSPlayerController? Userid { get; init; }
        public CCSPlayerController? Attacker { get; init; }
        public int DmgHealth { get; init; }
    }
    public class EventBombPlanted { public CCSPlayerController? Userid { get; init; } }
    public class EventBombDefused { public CCSPlayerController? Userid { get; init; } }
    public class EventPlayerTeam
    {
        public CCSPlayerController? Userid { get; init; }
        public int Team { get; init; } = 2;
    }
}

namespace CounterStrikeSharp.API.Modules.Cvars
{
    public sealed class ConVar
    {
        public static ConVar? Find(string _) => null;
        public T GetPrimitiveValue<T>() => default!;
    }
}

namespace CounterStrikeSharp.API.Modules.Timers
{
    [Flags]
    public enum TimerFlags { NONE = 0, REPEAT = 1 }
    public sealed class Timer
    {
        public bool Killed { get; private set; }
        public void Kill() => Killed = true;
    }
}

namespace CounterStrikeSharp.API.Modules.Utils
{
    public enum CsTeam { None = 0, Spectator = 1, Terrorist = 2, CounterTerrorist = 3 }
    public static class ChatColors
    {
        public const string Gold = "", Default = "", Red = "", Blue = "", Orange = "", Yellow = "", Green = "";
    }
}

namespace Brics.Managers
{
    public interface ICargoManager { int? GetPlayerRank(string steamId); }
    public sealed class FakeCargo(int? rank) : ICargoManager
    {
        public int? GetPlayerRank(string steamId) => rank;
    }

    public interface IMatchManager
    {
        MixState? GetCurrentMix();
        void ResetMix();
        void ClearSavedMixState();
    }

    public interface IKnifeRoundManager
    {
        bool IsActive { get; }
        void OnRoundEnd(CsTeam winnerTeam);
        void CancelKnifeRound();
        bool HandlePlayerTeamChange(CCSPlayerController player, CsTeam newTeam);
    }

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

    public interface IWarmupManager
    {
        HookResult OnItemPurchase(EventItemPurchase e, GameEventInfo i);
        void ResetState();
    }

    public static class MatchResetManager
    {
        public static int Calls;
        public static void ResetToInitialState(
            IMatchManager? m,
            IWarmupManager? w,
            IKnifeRoundManager? k,
            IMatchRoundLiveManager? l,
            string reason,
            bool announce,
            TimeSpan? demoFinalizationTimeout = null) => Calls++;
    }

    public sealed class FakeMatch : IMatchManager
    {
        public MixState? Current { get; set; }
        public MixState? GetCurrentMix() => Current;
        public void ResetMix() => Current = null;
        public void ClearSavedMixState() { }
    }

    public sealed class FakeKnife : IKnifeRoundManager
    {
        public bool IsActive { get; set; }
        public void OnRoundEnd(CsTeam winnerTeam) { }
        public void CancelKnifeRound() => IsActive = false;
        public bool HandlePlayerTeamChange(CCSPlayerController player, CsTeam newTeam) => false;
    }

    public sealed class FakeLive : IMatchRoundLiveManager
    {
        public bool IsLive { get; set; }
        public bool HasLiveStarted { get; set; }
        public void StartLive(MatchApiResponse config, bool team1IsCT) { IsLive = true; HasLiveStarted = true; }
        public void StopLive() { IsLive = false; HasLiveStarted = false; }
        public Task WaitForDemoFileFinalizationAsync(TimeSpan timeout) => Task.CompletedTask;
        public void OnRoundStart() { }
        public bool HandlePlayerTeamChange(CCSPlayerController player, CsTeam newTeam) => false;
    }

    public sealed class FakeRankApiClient : IRankApiClient
    {
        public List<RankMatchPayload> Sent { get; } = new();
        public Task SendMatchStatsAsync(RankMatchPayload payload)
        {
            Sent.Add(payload);
            return Task.CompletedTask;
        }
    }
}
