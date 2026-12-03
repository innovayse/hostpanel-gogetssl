using System.Net;
using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Tests.Application;

/// <summary>The product catalogue and the connection test.</summary>
public sealed class GoGetSslCatalogTests
{
    /// <summary>The documented products map to levels, coverage, SAN limits, terms and the cost of the shortest term in the account currency.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task ListProducts_MapsTheDocumentedProducts()
    {
        var harness = new ProviderHarness().WithLogin();
        harness.Stub.Reply(HttpMethod.Get, ProviderHarness.Path("account/balance"), HttpStatusCode.OK, GoGetSslSamples.Balance)
            .Reply(HttpMethod.Get, ProviderHarness.Path("products/ssl"), HttpStatusCode.OK, GoGetSslSamples.SslProducts);

        var result = await harness.Provider.ListProductsAsync(new CertificateCatalogContext(ProviderHarness.Server()), CancellationToken.None);

        var products = Assert.IsAssignableFrom<IReadOnlyList<CertificateProduct>>(result.Value);
        var ev = Assert.Single(products, product => product.Id == "175");
        Assert.Equal(CertificateValidationLevel.Extended, ev.ValidationLevel);
        Assert.Equal(CertificateCoverage.MultiDomain, ev.Coverage);
        Assert.Equal(250, ev.MaxSans);
        Assert.Equal(new[] { 12, 24, 36, 48, 60, 72 }, ev.TermsMonths);
        Assert.Equal(240m, ev.Cost);
        Assert.Equal("EUR", ev.Currency);
        var dv = Assert.Single(products, product => product.Id == "31");
        Assert.Equal(CertificateValidationLevel.Domain, dv.ValidationLevel);
        Assert.Equal(CertificateCoverage.Single, dv.Coverage);
        Assert.Equal(0, dv.MaxSans);
        Assert.Equal(8.7m, dv.Cost);
    }

    /// <summary>The connection test logs in and reads the balance.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task TestConnection_Accepted_IsConnected()
    {
        var harness = new ProviderHarness().WithLogin();
        harness.Stub.Reply(HttpMethod.Get, ProviderHarness.Path("account/balance"), HttpStatusCode.OK, GoGetSslSamples.Balance);

        var result = await harness.Provider.TestServerConnectionAsync(new PanelTestConnectionContext(ProviderHarness.Server()), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Connected, result.Outcome);
        var login = GoGetSslOrderTests.Form(harness.Stub.Last(HttpMethod.Post, ProviderHarness.Path("auth")).Body);
        Assert.Equal(ProviderHarness.User, login["user"]);
        Assert.Equal(ProviderHarness.Password, login["pass"]);
    }

    /// <summary>The connection test answers Unreachable, and does not throw, when GoGetSSL cannot be reached.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task TestConnection_Unreachable_IsUnreachable()
    {
        var harness = new ProviderHarness();
        harness.Stub.Drop(HttpMethod.Post, ProviderHarness.Path("auth"));

        var result = await harness.Provider.TestServerConnectionAsync(new PanelTestConnectionContext(ProviderHarness.Server()), CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
    }
}
