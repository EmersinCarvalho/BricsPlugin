using Brics.Models;

namespace Brics.Managers;

public interface IDemoManager
{
    void StartDemo(MatchApiResponse matchConfig);
    void StartDemo(string? matchId = null, string? mapName = null);
    void StopDemo(string reason = "solicitacao");
    bool IsStarting { get; }
    bool IsRecording { get; }
    bool IsFinalizing { get; }
    bool IsUploading { get; }
    string? CurrentDemoName { get; }
    string? CurrentDemoPath { get; }
}
