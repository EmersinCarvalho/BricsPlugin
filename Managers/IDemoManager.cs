using Brics.Models;

namespace Brics.Managers;

public interface IDemoManager
{
    void StartDemo(MatchApiResponse matchConfig);
    void StartDemo(string? matchId = null, string? mapName = null);
    void StopDemo();
    bool IsRecording { get; }
    string? CurrentDemoName { get; }
}
