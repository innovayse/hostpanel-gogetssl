using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Enums;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Application;

/// <summary>
/// Orders, renewals and the search by service reference. GoGetSSL takes no reseller reference with an order, so the
/// plugin keeps a placement per service reference in its store (<see cref="IGoGetSslPlacements"/>): written before the
/// order is sent, with the fingerprint of the CSR and the newest order id of the account at that moment, and completed
/// with the order id GoGetSSL answers. A retry with a completed placement answers the same order. A retry that finds a
/// placement still being placed (the answer was lost) searches the orders newer than that watermark for one with the
/// same CSR and common name. It places the order again only when the listing proves no such order exists, and throws
/// <see cref="GoGetSslApiFailureKind.Unsettled"/> when it cannot prove it, so a certificate is never bought twice. A
/// retry whose CSR differs from the placement's is refused with <see cref="PanelRefusalReason.CsrInvalid"/> before any
/// call, so the reference is never answered with, or placed under, an order bound to another CSR.
/// </summary>
internal sealed class GoGetSslOrderOperations
{
    /// <summary>Structured logger; it receives order ids and outcomes, never a CSR, a name or a contact.</summary>
    private readonly ILogger _logger;

    /// <summary>The placements and cancel marks in the plugin store.</summary>
    private readonly IGoGetSslPlacements _placements;

    /// <summary>Initializes the operations.</summary>
    /// <param name="logger">Structured logger.</param>
    /// <param name="placements">The placements in the plugin store.</param>
    public GoGetSslOrderOperations(ILogger logger, IGoGetSslPlacements placements)
    {
        _logger = logger;
        _placements = placements;
    }

    /// <summary>Places an order, or answers the one already placed under its service reference.</summary>
    /// <param name="api">The reseller account.</param>
    /// <param name="order">The order.</param>
    /// <param name="contact">The reseller contact from the settings, or <see langword="null"/> when they are incomplete.</param>
    /// <param name="renewedOrderId">For a renewal, the order it renews; otherwise <see langword="null"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order state, <c>AlreadyApplied</c> for an earlier order, or a refusal.</returns>
    /// <exception cref="GoGetSslApiException">The outcome is unknown, or an earlier attempt cannot be settled.</exception>
    public async Task<ValueResult<CertificateOrderState, PanelRefusalReason>> OrderAsync(
        IGoGetSslApi api,
        CertificateOrderContext order,
        GoGetSslContact? contact,
        string? renewedOrderId,
        CancellationToken ct)
    {
        var invalid = GoGetSslOrderRules.CheckProduct(order.ProductId, order.TermMonths)
            ?? GoGetSslOrderRules.CheckValidation(order.CommonName, order.Sans, order.Dcv);
        if (invalid is { } reason)
        {
            return Refused(reason);
        }

        if (contact is null)
        {
            _logger.LogWarning("GoGetSSL order refused before sending: the contact settings are missing or not valid.");
            return Refused(PanelRefusalReason.Other);
        }

        if (GoGetSslCsr.Fingerprint(order.CsrPem) is not { } fingerprint)
        {
            return Refused(PanelRefusalReason.CsrInvalid);
        }

        var serverId = order.Server.ServerId;
        var existing = await _placements.FindAsync(serverId, order.ServiceReference, ct);
        if (existing is not null && !string.Equals(existing.CsrFingerprint, fingerprint, StringComparison.Ordinal))
        {
            // The reference is already bound to an order (placed or possibly placed) for another CSR. Answering that
            // order would hand back a certificate for a key the caller no longer holds, and placing a second order
            // could buy twice, so a retry must keep its CSR; a new CSR goes through a reissue.
            _logger.LogWarning("GoGetSSL order refused: a retry under the same service reference carries a different CSR.");
            return Refused(PanelRefusalReason.CsrInvalid);
        }

        if (existing is { State: GoGetSslPlacementState.Placed, OrderId: { } placedId })
        {
            return await AnswerAsync(api, placedId, alreadyApplied: true, ct);
        }

        GoGetSslPlacement placement;
        if (existing is not null)
        {
            if (await RecoverAsync(api, existing, ct) is { } recoveredId)
            {
                await _placements.SaveAsync(serverId, order.ServiceReference, existing.Complete(recoveredId), ct);
                _logger.LogInformation("GoGetSSL order {OrderId} recovered after a lost answer.", recoveredId);
                return await AnswerAsync(api, recoveredId, alreadyApplied: true, ct);
            }

            // The listing proved the earlier attempt never reached GoGetSSL, so its reservation is reused.
            placement = existing;
        }
        else
        {
            var page = await api.ListRecentOrdersAsync(ct);
            if (!page.IsAccepted(out var recent))
            {
                return Refused(GoGetSslRefusals.ToReason(page.Refusal));
            }

            placement = GoGetSslPlacement.Reserve(fingerprint, order.CommonName, renewedOrderId, NewestId(recent));
            if (!await _placements.ReserveAsync(serverId, order.ServiceReference, placement, ct))
            {
                throw new GoGetSslApiException(GoGetSslApiFailureKind.Unsettled, "another attempt to place this order is running");
            }
        }

        return await PlaceAsync(api, order, contact, placement, renewedOrderId is not null, ct);
    }

    /// <summary>Finds the order placed under a service reference.</summary>
    /// <param name="api">The reseller account.</param>
    /// <param name="context">The account and the reference.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order state, <c>NotFound</c> when no order was placed under the reference, or a refusal.</returns>
    /// <exception cref="GoGetSslApiException">The outcome is unknown, or an earlier attempt cannot be settled.</exception>
    public async Task<ValueResult<CertificateOrderState, PanelRefusalReason>> FindAsync(
        IGoGetSslApi api,
        CertificateFindContext context,
        CancellationToken ct)
    {
        var existing = await _placements.FindAsync(context.Server.ServerId, context.ServiceReference, ct);
        if (existing is null)
        {
            return ValueResult<CertificateOrderState, PanelRefusalReason>.NotFound();
        }

        var orderId = existing.OrderId;
        if (existing.State != GoGetSslPlacementState.Placed || orderId is null)
        {
            orderId = await RecoverAsync(api, existing, ct);
            if (orderId is null)
            {
                return ValueResult<CertificateOrderState, PanelRefusalReason>.NotFound();
            }

            await _placements.SaveAsync(context.Server.ServerId, context.ServiceReference, existing.Complete(orderId), ct);
        }

        var read = await api.GetOrderAsync(orderId, ct);
        if (!read.IsAccepted(out var found))
        {
            return read.Refusal == GoGetSslFailure.NotFound
                ? ValueResult<CertificateOrderState, PanelRefusalReason>.NotFound()
                : Refused(GoGetSslRefusals.ToReason(read.Refusal));
        }

        return ValueResult<CertificateOrderState, PanelRefusalReason>.Done(GoGetSslOrderStates.ToState(found));
    }

    /// <summary>Builds a refusal.</summary>
    /// <param name="reason">The reason.</param>
    /// <returns>The result.</returns>
    private static ValueResult<CertificateOrderState, PanelRefusalReason> Refused(PanelRefusalReason reason)
    {
        return ValueResult<CertificateOrderState, PanelRefusalReason>.Refused(reason);
    }

    /// <summary>Finds the greatest order id of a listing.</summary>
    /// <param name="page">The listing.</param>
    /// <returns>The greatest valid order id, or <see langword="null"/> when the listing holds none.</returns>
    private static string? NewestId(GoGetSslOrderPage page)
    {
        string? newest = null;
        foreach (var summary in page.Orders)
        {
            if (GoGetSslOrderIds.IsValid(summary.OrderId) && (newest is null || GoGetSslOrderIds.IsNewer(summary.OrderId, newest)))
            {
                newest = summary.OrderId;
            }
        }

        return newest;
    }

    /// <summary>
    /// Tells whether a listing proves that no order newer than a placement's watermark is missing from it: either it
    /// holds every order of the account, or it is ordered newest first and reaches an order that is not newer than the
    /// watermark.
    /// </summary>
    /// <param name="page">The listing.</param>
    /// <param name="placement">The placement.</param>
    /// <returns><see langword="true"/> when every order the placement may have sent is in the listing.</returns>
    private static bool CoversPlacement(GoGetSslOrderPage page, GoGetSslPlacement placement)
    {
        if (page.HoldsEveryOrder)
        {
            return true;
        }

        var ids = page.Orders.Select(summary => summary.OrderId).Where(GoGetSslOrderIds.IsValid).ToList();
        for (var index = 1; index < ids.Count; index++)
        {
            if (!GoGetSslOrderIds.IsNewer(ids[index - 1], ids[index]))
            {
                return false;
            }
        }

        return ids.Any(id => !placement.MayHaveSent(id));
    }

    /// <summary>
    /// Looks for the order an earlier attempt of a placement sent, after its answer was lost: among the orders of the
    /// listing newer than the placement's watermark, the one with the same CSR and common name.
    /// </summary>
    /// <param name="api">The reseller account.</param>
    /// <param name="placement">The placement still being placed.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order id, or <see langword="null"/> when the listing proves the attempt placed no order.</returns>
    /// <exception cref="GoGetSslApiException">The listing cannot prove either way, or a read is refused or unknown.</exception>
    private async Task<string?> RecoverAsync(IGoGetSslApi api, GoGetSslPlacement placement, CancellationToken ct)
    {
        var page = await api.ListRecentOrdersAsync(ct);
        if (!page.IsAccepted(out var recent))
        {
            throw new GoGetSslApiException(GoGetSslApiFailureKind.Unsettled, "the order listing was refused, so an earlier attempt cannot be settled");
        }

        foreach (var summary in recent.Orders)
        {
            if (!GoGetSslOrderIds.IsValid(summary.OrderId) || !placement.MayHaveSent(summary.OrderId))
            {
                continue;
            }

            var read = await api.GetOrderAsync(summary.OrderId, ct);
            if (read.IsAccepted(out var candidate))
            {
                if (placement.Matches(candidate))
                {
                    return candidate.OrderId;
                }

                continue;
            }

            if (read.Refusal != GoGetSslFailure.NotFound)
            {
                throw new GoGetSslApiException(GoGetSslApiFailureKind.Unsettled, "an order of the listing could not be read, so an earlier attempt cannot be settled");
            }
        }

        if (CoversPlacement(recent, placement))
        {
            return null;
        }

        _logger.LogError("GoGetSSL order placement cannot be settled: an earlier attempt may have placed an order that is not in the listing. An operator must check the reseller account.");
        throw new GoGetSslApiException(GoGetSslApiFailureKind.Unsettled, "an earlier attempt may have placed an order, and the listing cannot prove it did not");
    }

    /// <summary>Sends an order under a reservation and records the order id GoGetSSL answers.</summary>
    /// <param name="api">The reseller account.</param>
    /// <param name="order">The order.</param>
    /// <param name="contact">The reseller contact.</param>
    /// <param name="placement">The reservation written before the send.</param>
    /// <param name="renewal">Whether the order is a renewal.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The state of the new order, or a refusal.</returns>
    /// <exception cref="GoGetSslApiException">The outcome is unknown; the reservation stays, so a retry searches first.</exception>
    private async Task<ValueResult<CertificateOrderState, PanelRefusalReason>> PlaceAsync(
        IGoGetSslApi api,
        CertificateOrderContext order,
        GoGetSslContact contact,
        GoGetSslPlacement placement,
        bool renewal,
        CancellationToken ct)
    {
        var form = new GoGetSslOrderForm(
            order.ProductId,
            order.TermMonths,
            order.CsrPem,
            GoGetSslDcvMethods.ToWire(order.Dcv.Method),
            GoGetSslOrderRules.PrimaryApprover(order.CommonName, order.Dcv),
            order.Sans,
            GoGetSslOrderRules.AdditionalApprovers(order.Sans, order.Dcv),
            contact,
            order.Organization);
        var placed = await api.PlaceOrderAsync(form, renewal, ct);
        if (!placed.IsAccepted(out var orderId))
        {
            // A clear refusal means GoGetSSL placed nothing, so the reservation goes and a corrected retry may order.
            await _placements.RemoveAsync(order.Server.ServerId, order.ServiceReference, ct);
            _logger.LogWarning("GoGetSSL refused an order: {Failure}.", placed.Refusal);
            return Refused(GoGetSslRefusals.ToReason(placed.Refusal));
        }

        await _placements.SaveAsync(order.Server.ServerId, order.ServiceReference, placement.Complete(orderId), ct);
        _logger.LogInformation("GoGetSSL order {OrderId} placed.", orderId);
        return await AnswerAsync(api, orderId, alreadyApplied: false, ct);
    }

    /// <summary>Reads an order and answers its state.</summary>
    /// <param name="api">The reseller account.</param>
    /// <param name="orderId">The order id.</param>
    /// <param name="alreadyApplied">Whether the order was placed by an earlier call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>Succeeded</c> or <c>AlreadyApplied</c> with the state, or a refusal.</returns>
    /// <exception cref="GoGetSslApiException">The order is unknown to GoGetSSL although it answered it, or the read is unknown.</exception>
    private static async Task<ValueResult<CertificateOrderState, PanelRefusalReason>> AnswerAsync(
        IGoGetSslApi api,
        string orderId,
        bool alreadyApplied,
        CancellationToken ct)
    {
        var read = await api.GetOrderAsync(orderId, ct);
        if (!read.IsAccepted(out var placed))
        {
            if (read.Refusal == GoGetSslFailure.NotFound)
            {
                throw new GoGetSslApiException(GoGetSslApiFailureKind.Unexpected, "get order status", "the order the plugin placed is not found");
            }

            return Refused(GoGetSslRefusals.ToReason(read.Refusal));
        }

        var state = GoGetSslOrderStates.ToState(placed);
        return alreadyApplied
            ? ValueResult<CertificateOrderState, PanelRefusalReason>.AlreadyDone(state)
            : ValueResult<CertificateOrderState, PanelRefusalReason>.Done(state);
    }
}
