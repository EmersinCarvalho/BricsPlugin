// Minimal game host for exercising the real GameEventManager without CS2 native calls.
using System.Collections.Concurrent;
using Brics.Models;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;

namespace CounterStrikeSharp.API
{
    public static class Server
    {
        public static string GameDirectory { get; set; } = string.Empty;
        public static ConcurrentQueue<Action> Frames { get; } = new();
        public static List<string> Commands { get; } = new();
        public static void ExecuteCommand(string command) => Commands.Add(command);
        public static void NextFrame(Action action) => Frames.Enqueue(action);
        public static void PrintToChatAll(string _) { }
        public static void DrainFrames() { while (Frames.TryDequeue(out var frame)) frame(); }
    }
}
namespace CounterStrikeSharp.API.Core
{
    public enum HookResult { Continue, Handled }
    public class BasePlugin
    {
        public List<Action> Timers { get; } = new();
        public void AddTimer(float _, Action action) => Timers.Add(action);
    }
    public class CCSPlayerController
    {
        public bool IsValid => true;
        public bool IsBot => false;
        public ulong SteamID { get; init; } = 76561198000000001;
        public string PlayerName => "Teste";
        public void ChangeTeam(CsTeam team) { }
        public List<string> Messages { get; } = new();
        public void PrintToChat(string message) => Messages.Add(message);
    }
    public class GameEventInfo { }
    public class EventRoundEnd { public int Winner { get; init; } = 2; }
    public class EventRoundMvp { public CCSPlayerController? Userid { get; init; } }
    public class EventItemPurchase { }
    public class EventPlayerDeath { }
    public class EventPlayerHurt { }
    public class EventBombPlanted { }
    public class EventBombDefused { }
    public class EventPlayerTeam
    {
        public CCSPlayerController? Userid => null;
        public int Team => 2;
    }
}
namespace CounterStrikeSharp.API.Modules.Utils
{
    public enum CsTeam { None, Spectator, Terrorist, CounterTerrorist }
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
    public interface IMatchManager { MixState? GetCurrentMix(); bool SelectServer(long serverId); }
    public static class GameplayBotManager
    {
        public static void ConfigureNoGameplayBots(string context) { }
    }
    public static class MatchTeamGuard
    {
        public static void Enforce(MatchApiResponse config, bool team1IsCT, string context) { }
    }
    public class FakeMusic : IMvpMusicRoundHandler
    {
        public int Calls;
        public void OnRoundStart() { }
        public HookResult OnRoundMvp(EventRoundMvp e)
        {
            Calls++;
            return HookResult.Continue;
        }
    }
    public interface IMatchRoundLiveManager
    {
        bool IsLive { get; }
        bool HasLiveStarted { get; }
        void StartLive(MatchApiResponse config, bool team1IsCT);
        void StopLive();
        void OnRoundStart();
        bool HandlePlayerTeamChange(CCSPlayerController player, CsTeam team);
    }
    public interface ILiveMatchStateManager : IAsyncDisposable
    {
        bool IsEnabled { get; }
        void OnMatchLoaded(MixState mix, string? currentMap);
        void OnWarmupStarted(MixState? mix, string? currentMap);
        void OnMatchLiveStarted(MatchApiResponse config, long serverId, bool team1IsCT);
        void OnRoundStart();
        void QueueRoundEndUpdate();
        void QueuePauseStateChanged(bool isPaused);
        void QueueMatchFinished();
        void QueueMatchCancelled(string reason);
        void OnPlayerConnectionChanged();
        void OnMatchReset();
        string GetDiagnosticStatus();
        string RequestManualSync();
    }
    public interface IWarmupManager { HookResult OnItemPurchase(EventItemPurchase e, GameEventInfo i); }
    public interface IRankStatsManager
    {
        void RecordRoundEnd(EventRoundEnd e);
        void RecordRoundMvp(EventRoundMvp e);
        RankMatchSnapshot? GetCurrentSnapshot();
        bool TryReconcileRoundRestore(int team1Rounds, int team2Rounds);
        Task FinishAndSendAsync();
        void RecordPlayerDeath(EventPlayerDeath e);
        void RecordPlayerHurt(EventPlayerHurt e);
        void RecordBombPlanted(EventBombPlanted e);
        void RecordBombDefused(EventBombDefused e);
    }
    public static class MatchResetManager
    {
        public static int Calls;
        public static void ResetToInitialState(IMatchManager? m, IWarmupManager? w, IKnifeRoundManager? k,
            IMatchRoundLiveManager? l, string reason, bool announce) => Calls++;
    }
    public class FakeMatch : IMatchManager
    {
        public MixState? Current { get; set; }
        public long? SelectedServerId { get; private set; }
        public MixState? GetCurrentMix() => Current;
        public bool SelectServer(long serverId)
        {
            SelectedServerId = serverId;
            return true;
        }
    }
    public class FakeLive : IMatchRoundLiveManager
    {
        public List<bool> Starts { get; } = new();
        public void StartLive(MatchApiResponse config, bool team1IsCT) => Starts.Add(team1IsCT);
        public bool IsLive { get; set; }
        public bool HasLiveStarted { get; set; }
        public void StopLive() { IsLive = false; HasLiveStarted = false; }
        public void OnRoundStart() { }
        public bool HandlePlayerTeamChange(CCSPlayerController player, CsTeam team) => false;
    }
    public class FakeRanks : IRankStatsManager
    {
        public int Finished;
        public Task FinishAndSendAsync() { Finished++; return Task.CompletedTask; }
        public void RecordRoundEnd(EventRoundEnd e) { }
        public void RecordRoundMvp(EventRoundMvp e) { }
        public RankMatchSnapshot? GetCurrentSnapshot() => null;
        public bool TryReconcileRoundRestore(int team1Rounds, int team2Rounds) => false;
        public void RecordPlayerDeath(EventPlayerDeath e) { }
        public void RecordPlayerHurt(EventPlayerHurt e) { }
        public void RecordBombPlanted(EventBombPlanted e) { }
        public void RecordBombDefused(EventBombDefused e) { }
    }
}
