using Brics.Models;
using System.Collections.Concurrent;

namespace Brics.Managers;

/// <summary>Sincroniza preferencias em segundo plano sem acessar APIs do jogo.</summary>
public sealed class MvpMusicService
{
    private readonly IMvpMusicApiClient _apiClient;
    private readonly MvpMusicCache _cache;
    private readonly CancellationToken _stopToken;
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _refreshLocks = new(StringComparer.Ordinal);

    public MvpMusicService(IMvpMusicApiClient apiClient, MvpMusicCache cache, CancellationToken stopToken)
    {
        _apiClient = apiClient;
        _cache = cache;
        _stopToken = stopToken;
    }

    public MvpMusicPreference? GetCachedPreference(string steamId) => _cache.Get(steamId);
    public bool TryGetPlayablePreference(string steamId, out MvpMusicPreference preference) => _cache.TryGetPlayable(steamId, out preference);

    public async Task RefreshPlayerAsync(string steamId)
    {
        if (string.IsNullOrWhiteSpace(steamId) || _stopToken.IsCancellationRequested)
            return;

        var refreshLock = _refreshLocks.GetOrAdd(steamId, _ => new SemaphoreSlim(1, 1));
        var lockTaken = false;
        try
        {
            await refreshLock.WaitAsync(_stopToken);
            lockTaken = true;
            var preference = await _apiClient.GetPreferenceAsync(steamId, _stopToken);
            if (preference == null)
                _cache.Remove(steamId);
            else
                _cache.Set(preference);
        }
        catch (OperationCanceledException) when (_stopToken.IsCancellationRequested) { }
        catch (Exception ex)
        {
            // O cache existente e propositalmente preservado durante indisponibilidade.
            Console.WriteLine($"[Brics] [MVP] Falha ao sincronizar SteamID={steamId}: {ex.Message}");
        }
        finally
        {
            if (lockTaken)
                refreshLock.Release();
        }
    }

    public Task RefreshPlayersAsync(IEnumerable<string> steamIds) =>
        Task.WhenAll(steamIds.Distinct(StringComparer.Ordinal).Select(RefreshPlayerAsync));
}
