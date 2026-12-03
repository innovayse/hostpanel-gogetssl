using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Enums;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Application;

/// <summary>The product catalogue and the connection test.</summary>
internal static class GoGetSslCatalogOperations
{
    /// <summary>Lists the products of the reseller account.</summary>
    /// <param name="api">The reseller account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The products, or a refusal.</returns>
    /// <exception cref="GoGetSslApiException">The outcome is unknown.</exception>
    public static async Task<ValueResult<IReadOnlyList<CertificateProduct>, PanelRefusalReason>> ListProductsAsync(
        IGoGetSslApi api,
        CancellationToken ct)
    {
        var listed = await api.ListProductsAsync(ct);
        return listed.IsAccepted(out var products)
            ? ValueResult<IReadOnlyList<CertificateProduct>, PanelRefusalReason>.Done(products)
            : ValueResult<IReadOnlyList<CertificateProduct>, PanelRefusalReason>.Refused(GoGetSslRefusals.ToReason(listed.Refusal));
    }

    /// <summary>Logs in and reads the account. Never throws for an account that cannot be reached: that is its answer.</summary>
    /// <param name="api">The reseller account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome of the test.</returns>
    public static async Task<PanelConnectionTestResult> TestAsync(IGoGetSslApi api, CancellationToken ct)
    {
        GoGetSslFailure? failure;
        try
        {
            failure = await api.TestAsync(ct);
        }
        catch (GoGetSslApiException)
        {
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.Unreachable);
        }

        return failure switch
        {
            null => PanelConnectionTestResult.Connected(null, null),
            GoGetSslFailure.AuthenticationFailed or GoGetSslFailure.AuthenticationRequired => PanelConnectionTestResult.Failed(PanelConnectionOutcome.AuthenticationFailed),
            _ => PanelConnectionTestResult.Failed(PanelConnectionOutcome.Unreachable),
        };
    }
}
