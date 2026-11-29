using System.Collections.Concurrent;
using Brics.Models;

namespace Brics.Managers;

/// <summary>
/// Cache thread-safe de preferencias. Uma falha de rede nunca remove a ultima
/// preferencia valida; apenas uma resposta valida sem preferencia a remove.
/// </summary>
public sealed class MvpMusicCache
{
    private readonly ConcurrentDictionary<string, MvpMusicPreference> _preferences = new(StringComparer.Ordinal);

    public bool TryGetPlayable(string steamId, out MvpMusicPreference preference)
    {
        if (_preferences.TryGetValue(steamId, out var cached) && cached.IsPlayable)
        {
            preference = cached;
            return true;
        }

        preference = null!;
        return false;
    }

    public MvpMusicPreference? Get(string steamId) =>
        _preferences.TryGetValue(steamId, out var preference) ? preference : null;

    public void Set(MvpMusicPreference preference)
    {
        if (!string.IsNullOrWhiteSpace(preference.SteamId))
            _preferences[preference.SteamId] = preference;
    }

    public void Remove(string steamId) => _preferences.TryRemove(steamId, out _);
}
