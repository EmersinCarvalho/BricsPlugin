using System.Text.Json.Serialization;

namespace Brics.Models;

/// <summary>Preferencia de musica MVP associada a um SteamID64.</summary>
public sealed class MvpMusicPreference
{
    [JsonPropertyName("steamId")]
    public string SteamId { get; init; } = string.Empty;

    [JsonPropertyName("musicId")]
    public string MusicId { get; init; } = string.Empty;

    [JsonPropertyName("soundEvent")]
    public string SoundEvent { get; init; } = string.Empty;

    [JsonPropertyName("soundPath")]
    public string SoundPath { get; init; } = string.Empty;

    [JsonPropertyName("displayName")]
    public string DisplayName { get; init; } = string.Empty;

    [JsonPropertyName("enabled")]
    public bool Enabled { get; init; }

    public bool IsPlayable => Enabled && !string.IsNullOrWhiteSpace(MusicId) &&
                              (!string.IsNullOrWhiteSpace(SoundPath) || !string.IsNullOrWhiteSpace(SoundEvent));
}

/// <summary>Envelope retornado pela API de preferencias MVP.</summary>
public sealed class MvpMusicPreferenceResponse
{
    [JsonPropertyName("success")]
    public bool Success { get; init; }

    [JsonPropertyName("data")]
    public MvpMusicPreference? Data { get; init; }
}
