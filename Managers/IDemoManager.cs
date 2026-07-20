namespace Brics.Managers;

public interface IDemoManager
{
    void StartDemo(string? matchId = null, string? mapName = null);
    void StopDemo(string reason = "solicitacao");
    bool IsStarting { get; }
    bool IsRecording { get; }
    string? CurrentDemoName { get; }
}
