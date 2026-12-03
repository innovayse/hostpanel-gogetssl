using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure.Storage;

/// <summary>
/// The placements and cancel marks in the host's plugin store (<see cref="IGoGetSslPlacements"/>). A placement key is
/// <c>gogetssl.order.&lt;server id&gt;.&lt;hash&gt;</c>, where the hash is the SHA-256 of the service reference, so a
/// reference of any length and alphabet fits the store's key rules and is not stored in clear. A cancel mark key is
/// <c>gogetssl.cancel.&lt;server id&gt;.&lt;order id&gt;</c>. A placement is JSON with its state written by name. A store
/// that offers <see cref="IPluginStoreAdvanced.SetIfAbsentAsync"/> makes the reservation atomic; a plain store reads first,
/// which leaves only the window of two concurrent first calls for the same reference, a case the host does not create.
/// On a store that offers expiry, every entry lives <see cref="PluginStoreLimits.MaxTimeToLive"/>: long enough for every
/// retry of the host, which keeps the order id once it has it, and short enough that the store's key quota is never filled
/// by finished orders.
/// </summary>
internal sealed class GoGetSslPlacementStore : IGoGetSslPlacements
{
    /// <summary>The prefix of a placement key.</summary>
    private const string PlacementPrefix = "gogetssl.order.";

    /// <summary>The prefix of a cancel mark key.</summary>
    private const string CancelPrefix = "gogetssl.cancel.";

    /// <summary>The value of a cancel mark.</summary>
    private const string Requested = "requested";

    /// <summary>The separator between the parts of a key.</summary>
    private const string Separator = ".";

    /// <summary>The JSON options of a placement: the state is written by its name, so a renumbered enum never changes a stored value.</summary>
    private static readonly JsonSerializerOptions Options = new() { Converters = { new JsonStringEnumConverter() } };

    /// <summary>The host's plugin-wide store.</summary>
    private readonly IPluginStore _store;

    /// <summary>Initializes the store.</summary>
    /// <param name="store">The host's plugin-wide store.</param>
    public GoGetSslPlacementStore(IPluginStore store)
    {
        _store = store;
    }

    /// <inheritdoc/>
    public async Task<GoGetSslPlacement?> FindAsync(int serverId, string serviceReference, CancellationToken ct)
    {
        var text = await _store.GetAsync(PlacementKey(serverId, serviceReference), ct);
        return text is null ? null : JsonSerializer.Deserialize<GoGetSslPlacement>(text, Options);
    }

    /// <inheritdoc/>
    public async Task<bool> ReserveAsync(int serverId, string serviceReference, GoGetSslPlacement placement, CancellationToken ct)
    {
        var key = PlacementKey(serverId, serviceReference);
        var text = JsonSerializer.Serialize(placement, Options);
        if (_store is IPluginStoreAdvanced advanced)
        {
            return await advanced.SetIfAbsentAsync(key, text, PluginStoreLimits.MaxTimeToLive, ct);
        }

        if (await _store.GetAsync(key, ct) is not null)
        {
            return false;
        }

        await _store.SetAsync(key, text, ct);
        return true;
    }

    /// <inheritdoc/>
    public Task SaveAsync(int serverId, string serviceReference, GoGetSslPlacement placement, CancellationToken ct)
    {
        return WriteAsync(PlacementKey(serverId, serviceReference), JsonSerializer.Serialize(placement, Options), ct);
    }

    /// <inheritdoc/>
    public Task RemoveAsync(int serverId, string serviceReference, CancellationToken ct)
    {
        return _store.RemoveAsync(PlacementKey(serverId, serviceReference), ct);
    }

    /// <inheritdoc/>
    public async Task<bool> IsCancelRequestedAsync(int serverId, string orderId, CancellationToken ct)
    {
        return await _store.GetAsync(CancelKey(serverId, orderId), ct) is not null;
    }

    /// <inheritdoc/>
    public Task MarkCancelRequestedAsync(int serverId, string orderId, CancellationToken ct)
    {
        return WriteAsync(CancelKey(serverId, orderId), Requested, ct);
    }

    /// <summary>Writes an entry, with the longest expiry when the store offers one.</summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the entry is written.</returns>
    private Task WriteAsync(string key, string value, CancellationToken ct)
    {
        return _store is IPluginStoreAdvanced advanced
            ? advanced.SetAsync(key, value, PluginStoreLimits.MaxTimeToLive, ct)
            : _store.SetAsync(key, value, ct);
    }

    /// <summary>Builds the key of a placement.</summary>
    /// <param name="serverId">The host's id of the reseller account.</param>
    /// <param name="serviceReference">The service reference.</param>
    /// <returns>The key.</returns>
    internal static string PlacementKey(int serverId, string serviceReference)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(serviceReference))).ToLowerInvariant();
        return PlacementPrefix + serverId.ToString(CultureInfo.InvariantCulture) + Separator + hash;
    }

    /// <summary>Builds the key of a cancel mark.</summary>
    /// <param name="serverId">The host's id of the reseller account.</param>
    /// <param name="orderId">The order id, digits only.</param>
    /// <returns>The key.</returns>
    internal static string CancelKey(int serverId, string orderId)
    {
        return CancelPrefix + serverId.ToString(CultureInfo.InvariantCulture) + Separator + orderId;
    }
}
