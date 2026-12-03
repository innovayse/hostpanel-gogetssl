using System.Net;
using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Tests.Application;

/// <summary>The promises of <see cref="IProvisioningCertificatePlugin"/> the SDK's <see cref="CertificateContract"/> checks, run against the stub API.</summary>
public sealed class GoGetSslContractTests
{
    /// <summary>Three identical orders buy once: the first succeeds, the repeats answer AlreadyApplied with the same order id.</summary>
    /// <returns>A task that completes when the check passed.</returns>
    [Fact]
    public async Task Order_Repeated_IsIdempotent()
    {
        var harness = new ProviderHarness().WithOrderAccepted();

        var first = await CertificateContract.AssertOrderIsIdempotentAsync(harness.Provider, harness.Order());

        Assert.Equal(GoGetSslSamples.OrderId, first.Value?.ProvisioningRef);
        Assert.Equal(1, harness.Stub.Count(HttpMethod.Post, ProviderHarness.Path("orders/add_ssl_order")));
    }

    /// <summary>A renewal repeated three times buys one renewal order.</summary>
    /// <returns>A task that completes when the check passed.</returns>
    [Fact]
    public async Task Renew_Repeated_IsIdempotent()
    {
        var harness = new ProviderHarness().WithLogin().WithOrders(("1300000", "active"));
        harness.Stub.Reply(HttpMethod.Post, ProviderHarness.Path("orders/add_ssl_renew_order"), HttpStatusCode.OK, GoGetSslSamples.Placed("1400001"));
        harness.WithProcessing("1400001");

        await CertificateContract.AssertRenewIsIdempotentAsync(
            harness.Provider,
            new CertificateRenewContext(harness.Order("svc-42-renew"), "1300000"));

        Assert.Equal(1, harness.Stub.Count(HttpMethod.Post, ProviderHarness.Path("orders/add_ssl_renew_order")));
    }

    /// <summary>The order placed under a service reference is found by it.</summary>
    /// <returns>A task that completes when the check passed.</returns>
    [Fact]
    public async Task FindOrder_AfterOrder_AnswersTheSameOrder()
    {
        var harness = new ProviderHarness().WithOrderAccepted();

        await CertificateContract.AssertOrderIsFoundByServiceReferenceAsync(harness.Provider, harness.Order());
    }

    /// <summary>An unknown reference and an unknown order are NotFound for find, status, download and cancel.</summary>
    /// <returns>A task that completes when the check passed.</returns>
    [Fact]
    public async Task UnknownOrder_IsNotFound()
    {
        var harness = new ProviderHarness().WithLogin().WithoutOrder("999");

        await CertificateContract.AssertUnknownOrderIsNotFoundAsync(
            harness.Provider,
            ProviderHarness.Server(),
            "svc-never-ordered",
            new PanelService(42, "999"));
    }

    /// <summary>A repeated cancel of an order that is not issued answers Pending and sends one request.</summary>
    /// <returns>A task that completes when the check passed.</returns>
    [Fact]
    public async Task Cancel_Repeated_IsIdempotent()
    {
        var harness = new ProviderHarness().WithLogin().WithProcessing(GoGetSslSamples.OrderId);
        harness.Stub.Reply(HttpMethod.Post, ProviderHarness.Path("orders/cancel_ssl_order/"), HttpStatusCode.OK, GoGetSslSamples.CancelRequested);

        var first = await CertificateContract.AssertCancelIsIdempotentAsync(harness.Provider, ProviderHarness.Action());

        Assert.Equal(PanelOperationOutcome.Pending, first.Outcome);
        Assert.Equal(1, harness.Stub.Count(HttpMethod.Post, ProviderHarness.Path("orders/cancel_ssl_order/")));
    }

    /// <summary>
    /// Revoke matches the manifest: GoGetSSL has no revocation call, the manifest does not declare
    /// <see cref="PluginCapabilities.CertificateRevoke"/>, so revoke answers NotSupported and sends nothing.
    /// </summary>
    /// <returns>A task that completes when the check passed.</returns>
    [Fact]
    public async Task Revoke_MatchesTheManifest()
    {
        var harness = new ProviderHarness();

        await CertificateContract.AssertRevokeMatchesCapabilityAsync(
            harness.Provider,
            ProviderHarness.Action(),
            revokeDeclared: PluginManifestTests.Declares(PluginCapabilities.CertificateRevoke));

        Assert.Empty(harness.Stub.Requests);
    }

    /// <summary>The documented catalogue is well formed.</summary>
    /// <returns>A task that completes when the check passed.</returns>
    [Fact]
    public async Task ListProducts_IsWellFormed()
    {
        var harness = new ProviderHarness().WithLogin();
        harness.Stub.Reply(HttpMethod.Get, ProviderHarness.Path("account/balance"), HttpStatusCode.OK, GoGetSslSamples.Balance)
            .Reply(HttpMethod.Get, ProviderHarness.Path("products/ssl"), HttpStatusCode.OK, GoGetSslSamples.SslProducts);

        var products = await CertificateContract.AssertCatalogIsWellFormedAsync(harness.Provider, new CertificateCatalogContext(ProviderHarness.Server()));

        Assert.Equal(3, products.Count);
    }

    /// <summary>The download of an issued order is well formed and holds no private key.</summary>
    /// <returns>A task that completes when the check passed.</returns>
    [Fact]
    public async Task Download_Issued_IsWellFormed()
    {
        var harness = new ProviderHarness().WithLogin().WithActive(GoGetSslSamples.OrderId, out var serial);

        var certificate = await CertificateContract.AssertDownloadIsWellFormedAsync(harness.Provider, ProviderHarness.On());

        Assert.Equal(serial, certificate.SerialNumber);
    }

    /// <summary>The validation steps of a pending order carry the instructions of their method and none of another.</summary>
    /// <returns>A task that completes when the check passed.</returns>
    [Fact]
    public async Task GetStatus_ValidationSteps_AreWellFormed()
    {
        var harness = new ProviderHarness().WithLogin().WithProcessing(GoGetSslSamples.OrderId);

        var state = await CertificateContract.AssertValidationStepsAreWellFormedAsync(harness.Provider, ProviderHarness.On());

        Assert.NotEmpty(state.ValidationSteps);
    }

    /// <summary>The download of an order still in validation is refused with NotIssuedYet.</summary>
    /// <returns>A task that completes when the check passed.</returns>
    [Fact]
    public async Task Download_BeforeIssue_IsRefused()
    {
        var harness = new ProviderHarness().WithLogin().WithProcessing(GoGetSslSamples.OrderId);

        await CertificateContract.AssertDownloadBeforeIssueIsRefusedAsync(harness.Provider, ProviderHarness.On());
    }

    /// <summary>The order, renewal and reissue contexts the plugin receives print the CSR, approver and contact masked.</summary>
    [Fact]
    public void Contexts_HidePersonalData()
    {
        var harness = new ProviderHarness();

        CertificateContract.AssertContextsHidePersonalData(
            harness.Order(
                dcv: new CertificateDcvChoice(CertificateDcvMethod.Email, ProviderHarness.Approver)
                {
                    ApproverEmails = new Dictionary<string, string> { ["www.example.test"] = "webmaster@example.test" },
                },
                organization: ProviderHarness.Organization() with { GivenName = "Anna", FamilyName = "Petrosyan" }));
    }
}
