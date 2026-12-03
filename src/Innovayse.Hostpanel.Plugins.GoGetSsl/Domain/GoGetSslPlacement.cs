using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;

/// <summary>
/// The plugin's record of one order placed under a host service reference. GoGetSSL takes no reference of the reseller
/// with an order and cannot be searched by one, so this record, kept in the plugin store, is what makes an order
/// idempotent: it is written as <see cref="GoGetSslPlacementState.Placing"/> before the order is sent and as
/// <see cref="GoGetSslPlacementState.Placed"/> with the order id once GoGetSSL answered. It holds no CSR, only its
/// fingerprint, and no personal data.
/// </summary>
/// <param name="State">Where the placement stands.</param>
/// <param name="OrderId">The GoGetSSL order id once placed, otherwise <see langword="null"/>.</param>
/// <param name="CsrFingerprint">The fingerprint of the order's CSR, used to recognise the order after a lost answer.</param>
/// <param name="CommonName">The common name of the order, lower case.</param>
/// <param name="RenewedOrderId">For a renewal, the order it renews, which never counts as the lost order; otherwise <see langword="null"/>.</param>
/// <param name="Watermark">
/// The newest order id of the account just before the order was sent, or <see langword="null"/> when the account held
/// none. An order this placement sent can only be newer, so the search for a lost answer stops at it.
/// </param>
public sealed record GoGetSslPlacement(
    GoGetSslPlacementState State,
    string? OrderId,
    string CsrFingerprint,
    string CommonName,
    string? RenewedOrderId,
    string? Watermark)
{
    /// <summary>Builds the record written before an order is sent.</summary>
    /// <param name="csrFingerprint">The fingerprint of the CSR.</param>
    /// <param name="commonName">The common name.</param>
    /// <param name="renewedOrderId">The order a renewal renews, or <see langword="null"/>.</param>
    /// <param name="watermark">The newest order id of the account now, or <see langword="null"/> for none.</param>
    /// <returns>The record.</returns>
    public static GoGetSslPlacement Reserve(string csrFingerprint, string commonName, string? renewedOrderId, string? watermark)
    {
        return new GoGetSslPlacement(GoGetSslPlacementState.Placing, null, csrFingerprint, commonName, renewedOrderId, watermark);
    }

    /// <summary>Builds the record of the order GoGetSSL answered.</summary>
    /// <param name="orderId">The order id.</param>
    /// <returns>The record.</returns>
    public GoGetSslPlacement Complete(string orderId)
    {
        return this with { State = GoGetSslPlacementState.Placed, OrderId = orderId };
    }

    /// <summary>Tells whether an order of the listing may have been sent by this placement: it is newer than the watermark.</summary>
    /// <param name="orderId">The order id, valid.</param>
    /// <returns><see langword="true"/> when the order is newer than the watermark, or there is no watermark.</returns>
    public bool MayHaveSent(string orderId)
    {
        return Watermark is null || GoGetSslOrderIds.IsNewer(orderId, Watermark);
    }

    /// <summary>Tells whether an order GoGetSSL holds is the one this placement sent.</summary>
    /// <param name="order">The order.</param>
    /// <returns><see langword="true"/> when its CSR and common name are this placement's and it is not the renewed order.</returns>
    public bool Matches(GoGetSslOrder order)
    {
        ArgumentNullException.ThrowIfNull(order);
        return !string.Equals(order.OrderId, RenewedOrderId, StringComparison.Ordinal)
            && string.Equals(order.CsrFingerprint, CsrFingerprint, StringComparison.Ordinal)
            && string.Equals(order.CommonName, CommonName, StringComparison.OrdinalIgnoreCase);
    }
}
