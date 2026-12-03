using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Application.Interfaces;

/// <summary>
/// The plugin's records in the host's plugin store: the placement of each order by service reference, and the cancel
/// requests already sent. Every key is scoped by the reseller account (the host's server id), because one plugin store
/// serves every account.
/// </summary>
internal interface IGoGetSslPlacements
{
    /// <summary>Reads the placement of a service reference.</summary>
    /// <param name="serverId">The host's id of the reseller account.</param>
    /// <param name="serviceReference">The host's service reference of the order.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The placement, or <see langword="null"/> when none was written.</returns>
    Task<GoGetSslPlacement?> FindAsync(int serverId, string serviceReference, CancellationToken ct);

    /// <summary>Writes the placement of a service reference only when there is none yet.</summary>
    /// <param name="serverId">The host's id of the reseller account.</param>
    /// <param name="serviceReference">The host's service reference.</param>
    /// <param name="placement">The placement to write.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when it was written, <see langword="false"/> when another attempt wrote one first.</returns>
    Task<bool> ReserveAsync(int serverId, string serviceReference, GoGetSslPlacement placement, CancellationToken ct);

    /// <summary>Replaces the placement of a service reference.</summary>
    /// <param name="serverId">The host's id of the reseller account.</param>
    /// <param name="serviceReference">The host's service reference.</param>
    /// <param name="placement">The placement.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when it is written.</returns>
    Task SaveAsync(int serverId, string serviceReference, GoGetSslPlacement placement, CancellationToken ct);

    /// <summary>Removes the placement of a service reference, after GoGetSSL clearly refused the order.</summary>
    /// <param name="serverId">The host's id of the reseller account.</param>
    /// <param name="serviceReference">The host's service reference.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when it is removed.</returns>
    Task RemoveAsync(int serverId, string serviceReference, CancellationToken ct);

    /// <summary>Tells whether a cancel was already requested for an order.</summary>
    /// <param name="serverId">The host's id of the reseller account.</param>
    /// <param name="orderId">The order id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when one was requested.</returns>
    Task<bool> IsCancelRequestedAsync(int serverId, string orderId, CancellationToken ct);

    /// <summary>Records that a cancel was requested for an order, so a repeat does not send it again.</summary>
    /// <param name="serverId">The host's id of the reseller account.</param>
    /// <param name="orderId">The order id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when it is written.</returns>
    Task MarkCancelRequestedAsync(int serverId, string orderId, CancellationToken ct);
}
