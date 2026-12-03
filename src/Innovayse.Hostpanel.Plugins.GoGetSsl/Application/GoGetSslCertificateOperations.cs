using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Enums;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Application;

/// <summary>
/// The operations on an order the host already holds by its provisioning reference, the GoGetSSL order id: status,
/// download, reissue and cancel. A reference that is not an order id is answered as not found without a call.
/// </summary>
internal sealed class GoGetSslCertificateOperations
{
    /// <summary>Structured logger; it receives order ids and outcomes, never a CSR, a certificate or a name.</summary>
    private readonly ILogger _logger;

    /// <summary>The cancel marks in the plugin store.</summary>
    private readonly IGoGetSslPlacements _placements;

    /// <summary>Initializes the operations.</summary>
    /// <param name="logger">Structured logger.</param>
    /// <param name="placements">The placements and cancel marks in the plugin store.</param>
    public GoGetSslCertificateOperations(ILogger logger, IGoGetSslPlacements placements)
    {
        _logger = logger;
        _placements = placements;
    }

    /// <summary>Reads where an order stands.</summary>
    /// <param name="api">The reseller account.</param>
    /// <param name="service">The service; its provisioning reference is the order id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The state, <c>NotFound</c> or a refusal.</returns>
    /// <exception cref="GoGetSslApiException">The outcome is unknown.</exception>
    public async Task<ValueResult<CertificateOrderState, PanelRefusalReason>> StatusAsync(
        IGoGetSslApi api,
        PanelService service,
        CancellationToken ct)
    {
        if (!GoGetSslOrderIds.IsValid(service.ProvisioningRef) || service.ProvisioningRef is not { } orderId)
        {
            return ValueResult<CertificateOrderState, PanelRefusalReason>.NotFound();
        }

        var read = await api.GetOrderAsync(orderId, ct);
        if (!read.IsAccepted(out var order))
        {
            return NotFoundOrRefused<CertificateOrderState>(read.Refusal);
        }

        return ValueResult<CertificateOrderState, PanelRefusalReason>.Done(GoGetSslOrderStates.ToState(order));
    }

    /// <summary>Downloads the issued certificate and its chain.</summary>
    /// <param name="api">The reseller account.</param>
    /// <param name="service">The service; its provisioning reference is the order id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The certificate, <c>NotFound</c>, or a refusal (<see cref="PanelRefusalReason.NotIssuedYet"/> before issuance).</returns>
    /// <exception cref="GoGetSslApiException">The outcome is unknown, or the answer is not one readable certificate.</exception>
    public async Task<ValueResult<IssuedCertificate, PanelRefusalReason>> DownloadAsync(
        IGoGetSslApi api,
        PanelService service,
        CancellationToken ct)
    {
        if (!GoGetSslOrderIds.IsValid(service.ProvisioningRef) || service.ProvisioningRef is not { } orderId)
        {
            return ValueResult<IssuedCertificate, PanelRefusalReason>.NotFound();
        }

        var read = await api.GetOrderAsync(orderId, ct);
        if (!read.IsAccepted(out var order))
        {
            return NotFoundOrRefused<IssuedCertificate>(read.Refusal);
        }

        var status = GoGetSslOrderStatuses.ToStatus(order.StatusWord, order.HasCertificate);
        if (status == CertificateStatus.Issued && order.CertificatePem is { } pem)
        {
            return ValueResult<IssuedCertificate, PanelRefusalReason>.Done(GoGetSslCertificates.Read(pem, order.ChainPem));
        }

        return ValueResult<IssuedCertificate, PanelRefusalReason>.Refused(
            status is CertificateStatus.Pending or CertificateStatus.Validating ? PanelRefusalReason.NotIssuedYet : PanelRefusalReason.Other);
    }

    /// <summary>Reissues the certificate of an issued order with a new CSR.</summary>
    /// <param name="api">The reseller account.</param>
    /// <param name="context">The order, the CSR, the names and the validation.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The state of the order, <c>NotFound</c>, or a refusal.</returns>
    /// <exception cref="GoGetSslApiException">The outcome is unknown.</exception>
    public async Task<ValueResult<CertificateOrderState, PanelRefusalReason>> ReissueAsync(
        IGoGetSslApi api,
        CertificateReissueContext context,
        CancellationToken ct)
    {
        if (!GoGetSslOrderIds.IsValid(context.Service.ProvisioningRef) || context.Service.ProvisioningRef is not { } orderId)
        {
            return ValueResult<CertificateOrderState, PanelRefusalReason>.NotFound();
        }

        if (GoGetSslOrderRules.CheckValidation(context.CommonName, context.Sans, context.Dcv) is { } invalid)
        {
            return ValueResult<CertificateOrderState, PanelRefusalReason>.Refused(invalid);
        }

        if (GoGetSslCsr.Fingerprint(context.CsrPem) is null)
        {
            return ValueResult<CertificateOrderState, PanelRefusalReason>.Refused(PanelRefusalReason.CsrInvalid);
        }

        var read = await api.GetOrderAsync(orderId, ct);
        if (!read.IsAccepted(out var order))
        {
            return NotFoundOrRefused<CertificateOrderState>(read.Refusal);
        }

        if (GoGetSslOrderStatuses.ToStatus(order.StatusWord, order.HasCertificate) != CertificateStatus.Issued)
        {
            return ValueResult<CertificateOrderState, PanelRefusalReason>.Refused(PanelRefusalReason.NotIssuedYet);
        }

        var form = new GoGetSslReissueForm(
            orderId,
            context.CsrPem,
            GoGetSslDcvMethods.ToWire(context.Dcv.Method),
            GoGetSslOrderRules.PrimaryApprover(context.CommonName, context.Dcv),
            context.Sans,
            GoGetSslOrderRules.AdditionalApprovers(context.Sans, context.Dcv));
        var reissued = await api.ReissueAsync(form, ct);
        if (!reissued.IsAccepted(out var reissuedId))
        {
            _logger.LogWarning("GoGetSSL refused to reissue order {OrderId}: {Failure}.", orderId, reissued.Refusal);
            return NotFoundOrRefused<CertificateOrderState>(reissued.Refusal);
        }

        _logger.LogInformation("GoGetSSL order {OrderId} reissue started.", reissuedId);
        return ValueResult<CertificateOrderState, PanelRefusalReason>.Done(await ReadAfterReissueAsync(api, reissuedId, ct));
    }

    /// <summary>
    /// Reads the order after GoGetSSL accepted a reissue. The reissue is already started and is not idempotent, so a read that
    /// fails or is refused must never turn into an exception or a refusal: the host would send the reissue again. The order
    /// then answers as <see cref="CertificateStatus.Validating"/> and the host's next status poll reads the real state.
    /// </summary>
    /// <param name="api">The reseller account.</param>
    /// <param name="orderId">The order id the reissue answered.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The state of the order.</returns>
    private async Task<CertificateOrderState> ReadAfterReissueAsync(IGoGetSslApi api, string orderId, CancellationToken ct)
    {
        try
        {
            var after = await api.GetOrderAsync(orderId, ct);
            if (after.IsAccepted(out var current))
            {
                return GoGetSslOrderStates.ToState(current);
            }
        }
        catch (GoGetSslApiException exception)
        {
            _logger.LogWarning("GoGetSSL order {OrderId} was reissued but could not be read afterwards: {Kind}.", orderId, exception.Kind);
        }

        return new CertificateOrderState(orderId, CertificateStatus.Validating, []);
    }

    /// <summary>
    /// Cancels an order that is not issued. GoGetSSL reviews a cancel request within 2 to 48 hours, so an accepted request
    /// answers <c>Pending</c>, is recorded, and is not sent again while the order is still open.
    /// </summary>
    /// <param name="api">The reseller account.</param>
    /// <param name="context">The account, the order and the host's reason.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>Pending</c>, <c>AlreadyApplied</c>, <c>NotFound</c> or <c>Refused</c>.</returns>
    /// <exception cref="GoGetSslApiException">The outcome is unknown.</exception>
    public async Task<PanelActionResult> CancelAsync(IGoGetSslApi api, CertificateActionContext context, CancellationToken ct)
    {
        if (!GoGetSslOrderIds.IsValid(context.Service.ProvisioningRef) || context.Service.ProvisioningRef is not { } orderId)
        {
            return PanelActionResult.NotFound();
        }

        var read = await api.GetOrderAsync(orderId, ct);
        if (!read.IsAccepted(out var order))
        {
            return read.Refusal == GoGetSslFailure.NotFound
                ? PanelActionResult.NotFound()
                : PanelActionResult.Refused(GoGetSslRefusals.ToReason(read.Refusal));
        }

        switch (GoGetSslOrderStatuses.ToStatus(order.StatusWord, order.HasCertificate))
        {
            case CertificateStatus.Cancelled:
            case CertificateStatus.Rejected:
                return PanelActionResult.AlreadyDone();
            case CertificateStatus.Issued:
            case CertificateStatus.Revoked:
            case CertificateStatus.Expired:
                return PanelActionResult.Refused(PanelRefusalReason.Other);
            case CertificateStatus.Pending:
            case CertificateStatus.Validating:
                break;
            default:
                throw new GoGetSslApiException(GoGetSslApiFailureKind.Unexpected, "the order has a status the plugin does not know");
        }

        var serverId = context.Server.ServerId;
        if (await _placements.IsCancelRequestedAsync(serverId, orderId, ct))
        {
            return PanelActionResult.Pending();
        }

        var failure = await api.RequestCancelAsync(orderId, context.Reason, ct);
        if (failure is { } refused)
        {
            _logger.LogWarning("GoGetSSL refused to cancel order {OrderId}: {Failure}.", orderId, refused);
            return refused == GoGetSslFailure.NotFound
                ? PanelActionResult.NotFound()
                : PanelActionResult.Refused(GoGetSslRefusals.ToReason(refused));
        }

        await _placements.MarkCancelRequestedAsync(serverId, orderId, ct);
        _logger.LogInformation("GoGetSSL cancel of order {OrderId} requested.", orderId);
        return PanelActionResult.Pending();
    }

    /// <summary>Answers a refusal of a read: <c>NotFound</c> for a missing order, otherwise <c>Refused</c>.</summary>
    /// <typeparam name="T">The kind of value the operation answers.</typeparam>
    /// <param name="failure">The refusal.</param>
    /// <returns>The result.</returns>
    private static ValueResult<T, PanelRefusalReason> NotFoundOrRefused<T>(GoGetSslFailure failure)
        where T : class
    {
        return failure == GoGetSslFailure.NotFound
            ? ValueResult<T, PanelRefusalReason>.NotFound()
            : ValueResult<T, PanelRefusalReason>.Refused(GoGetSslRefusals.ToReason(failure));
    }
}
