using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Application;

/// <summary>
/// GoGetSSL as a Hostpanel certificate plugin (<see cref="IProvisioningCertificatePlugin"/>). One instance serves every
/// GoGetSSL reseller account: each call carries its server record, whose user name and password are the reseller user
/// name and API password. The provisioning reference of a certificate is its GoGetSSL order id.
/// </summary>
/// <remarks>
/// <para>
/// Idempotency. GoGetSSL takes no reseller reference with an order and cannot be searched by one, so the plugin keeps the
/// mapping from the host's service reference to the order id in its plugin store, written before the order is sent
/// (<see cref="GoGetSslOrderOperations"/>). A retry after a lost answer finds the order by its CSR among the orders placed
/// since, and never buys a second time; when that cannot be proven the call throws and an operator decides.
/// </para>
/// <para>
/// Keys and personal data. The plugin never takes a private key: it sends the CSR, which it never logs or stores (only its
/// fingerprint). The credentials travel only to <c>my.gogetssl.com</c> over HTTPS; the auth key GoGetSSL answers is kept in
/// memory only. Contact members of GoGetSSL's answers are not read.
/// </para>
/// <para>
/// Termination. GoGetSSL reviews a cancel request within 2 to 48 hours, so a cancel answers <c>Pending</c> until the order
/// shows as cancelled. The API has no revocation call, so <see cref="RevokeAsync"/> answers <c>NotSupported</c>.
/// </para>
/// </remarks>
public sealed class GoGetSslProvisioningProvider : ProvisioningProviderBase, IProvisioningCertificatePlugin
{
    /// <summary>The plugin id as declared in plugin.json.</summary>
    public const string PluginId = "gogetssl";

    /// <summary>The host's transport, the only way the plugin reaches GoGetSSL.</summary>
    private readonly IPanelTransport _transport;

    /// <summary>The clock the deadline of a call is measured on.</summary>
    private readonly TimeProvider _time;

    /// <summary>The auth keys of the reseller accounts, shared by every call of this instance.</summary>
    private readonly GoGetSslSessionCache _sessions = new();

    /// <summary>Orders, renewals and the search by service reference.</summary>
    private readonly GoGetSslOrderOperations _orders;

    /// <summary>Status, download, reissue and cancel.</summary>
    private readonly GoGetSslCertificateOperations _certificates;

    /// <summary>Initializes the provider; called by the plugin activator through its one public constructor.</summary>
    /// <param name="configuration">The configuration the host composed for this plugin; it holds the contact settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="transport">The host's transport, which creates the client every request is sent on.</param>
    /// <param name="store">The host's plugin-wide store, where the placements of the orders are kept.</param>
    public GoGetSslProvisioningProvider(
        IConfiguration configuration,
        ILogger<GoGetSslProvisioningProvider> logger,
        IPanelTransport transport,
        IPluginStore store)
        : this(configuration, logger, transport, store, TimeProvider.System)
    {
    }

    /// <summary>Test seam: initializes the provider with a clock the test controls. Internal, so the activator never sees it.</summary>
    /// <param name="configuration">The configuration the host composed for this plugin.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="transport">The host's transport.</param>
    /// <param name="store">The host's plugin-wide store.</param>
    /// <param name="time">The clock the deadline of a call is measured on.</param>
    internal GoGetSslProvisioningProvider(
        IConfiguration configuration,
        ILogger<GoGetSslProvisioningProvider> logger,
        IPanelTransport transport,
        IPluginStore store,
        TimeProvider time)
        : base(PluginId, configuration, logger)
    {
        _transport = transport;
        _time = time;
        var placements = new GoGetSslPlacementStore(store);
        _orders = new GoGetSslOrderOperations(logger, placements);
        _certificates = new GoGetSslCertificateOperations(logger, placements);
    }

    /// <inheritdoc/>
    public Task<ValueResult<IReadOnlyList<CertificateProduct>, PanelRefusalReason>> ListProductsAsync(
        CertificateCatalogContext context,
        CancellationToken ct)
    {
        return OnAccountAsync(context.Server, Denied<IReadOnlyList<CertificateProduct>>(), api => GoGetSslCatalogOperations.ListProductsAsync(api, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<CertificateOrderState, PanelRefusalReason>> OrderAsync(CertificateOrderContext context, CancellationToken ct)
    {
        return OnAccountAsync(context.Server, Denied<CertificateOrderState>(), api => _orders.OrderAsync(api, context, Contact(), null, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<CertificateOrderState, PanelRefusalReason>> FindOrderAsync(CertificateFindContext context, CancellationToken ct)
    {
        return OnAccountAsync(context.Server, Denied<CertificateOrderState>(), api => _orders.FindAsync(api, context, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<CertificateOrderState, PanelRefusalReason>> GetStatusAsync(PanelAccountContext context, CancellationToken ct)
    {
        return OnAccountAsync(context.Server, Denied<CertificateOrderState>(), api => _certificates.StatusAsync(api, context.Service, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<IssuedCertificate, PanelRefusalReason>> DownloadAsync(PanelAccountContext context, CancellationToken ct)
    {
        return OnAccountAsync(context.Server, Denied<IssuedCertificate>(), api => _certificates.DownloadAsync(api, context.Service, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<CertificateOrderState, PanelRefusalReason>> ReissueAsync(CertificateReissueContext context, CancellationToken ct)
    {
        return OnAccountAsync(context.Server, Denied<CertificateOrderState>(), api => _certificates.ReissueAsync(api, context, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<CertificateOrderState, PanelRefusalReason>> RenewAsync(CertificateRenewContext context, CancellationToken ct)
    {
        if (!GoGetSslOrderIds.IsValid(context.PreviousProvisioningRef))
        {
            return Task.FromResult(ValueResult<CertificateOrderState, PanelRefusalReason>.NotFound());
        }

        return OnAccountAsync(
            context.Order.Server,
            Denied<CertificateOrderState>(),
            api => _orders.OrderAsync(api, context.Order, Contact(), context.PreviousProvisioningRef, ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> CancelAsync(CertificateActionContext context, CancellationToken ct)
    {
        return OnAccountAsync(context.Server, PanelActionResult.Refused(PanelRefusalReason.AccessDenied), api => _certificates.CancelAsync(api, context, ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> RevokeAsync(CertificateActionContext context, CancellationToken ct)
    {
        // The GoGetSSL reseller API documents no revocation call.
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(PanelActionResult.NotSupported());
    }

    /// <inheritdoc/>
    public Task<PanelConnectionTestResult> TestServerConnectionAsync(PanelTestConnectionContext context, CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            PanelConnectionTestResult.Failed(PanelConnectionOutcome.NotConfigured),
            api => GoGetSslCatalogOperations.TestAsync(api, ct));
    }

    /// <summary>Builds the answer of an operation that returns a value when the saved server cannot be called.</summary>
    /// <typeparam name="T">The kind of value the operation answers.</typeparam>
    /// <returns>A refusal with <see cref="PanelRefusalReason.AccessDenied"/>.</returns>
    private static ValueResult<T, PanelRefusalReason> Denied<T>()
        where T : class
    {
        return ValueResult<T, PanelRefusalReason>.Refused(PanelRefusalReason.AccessDenied);
    }

    /// <summary>Reads the reseller contact from the settings.</summary>
    /// <returns>The contact, or <see langword="null"/> when a setting is missing or not valid.</returns>
    private GoGetSslContact? Contact()
    {
        return GoGetSslContact.TryCreate(GetConfig);
    }

    /// <summary>Runs an operation against the reseller account a saved server points to.</summary>
    /// <typeparam name="TResult">The kind of answer the operation gives.</typeparam>
    /// <param name="server">The server record the host saved.</param>
    /// <param name="unusable">The answer when the record cannot be called: no credentials, no SSL, or another host or port. Nothing is sent then.</param>
    /// <param name="run">The operation.</param>
    /// <returns>The answer of the operation, or <paramref name="unusable"/>.</returns>
    private Task<TResult> OnAccountAsync<TResult>(PanelServerConnection server, TResult unusable, Func<IGoGetSslApi, Task<TResult>> run)
    {
        var endpoint = GoGetSslEndpoint.TryCreate(server);
        return endpoint is null
            ? Task.FromResult(unusable)
            : run(new GoGetSslApiClient(_transport.CreateClient(), endpoint, _sessions, _time, Logger, GoGetSslLimits.Default));
    }
}
