using System.Collections.Concurrent;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure;

/// <summary>
/// The auth keys of the reseller accounts, kept in memory only and keyed by a one-way identifier of the credentials, so
/// one login serves many calls and a changed password logs in again. A key is never written to the plugin store, a log
/// line or an answer; when the process ends it is gone and the next call logs in. GoGetSSL keeps a key for 365 days, and
/// a key it no longer accepts is forgotten and replaced on the call that finds out.
/// </summary>
internal sealed class GoGetSslSessionCache
{
    /// <summary>The auth key of each credential identifier.</summary>
    private readonly ConcurrentDictionary<string, string> _keys = new(StringComparer.Ordinal);

    /// <summary>Reads the auth key of a credential identifier.</summary>
    /// <param name="credentialId">The identifier.</param>
    /// <returns>The key, or <see langword="null"/> when none is cached.</returns>
    public string? Find(string credentialId)
    {
        return _keys.TryGetValue(credentialId, out var key) ? key : null;
    }

    /// <summary>Keeps the auth key of a credential identifier.</summary>
    /// <param name="credentialId">The identifier.</param>
    /// <param name="key">The key.</param>
    public void Keep(string credentialId, string key)
    {
        _keys[credentialId] = key;
    }

    /// <summary>Forgets an auth key GoGetSSL no longer accepts, unless another call already replaced it.</summary>
    /// <param name="credentialId">The identifier.</param>
    /// <param name="key">The key that was refused.</param>
    public void Forget(string credentialId, string key)
    {
        _keys.TryRemove(new KeyValuePair<string, string>(credentialId, key));
    }
}
