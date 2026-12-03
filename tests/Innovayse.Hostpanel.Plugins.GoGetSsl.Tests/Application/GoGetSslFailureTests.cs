using System.Net;
using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Enums;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Tests.Application;

/// <summary>Vendor errors, authentication, unreachable vendor, and what never reaches a log line or an exception.</summary>
public sealed class GoGetSslFailureTests
{
    /// <summary>A key GoGetSSL no longer accepts is replaced by one fresh login, and the call is repeated once.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Call_AuthKeyRefused_LogsInAgainAndRepeats()
    {
        var harness = new ProviderHarness();
        var status = ProviderHarness.Path("orders/status/" + GoGetSslSamples.OrderId);
        harness.Stub.Reply(HttpMethod.Post, ProviderHarness.Path("auth"), HttpStatusCode.OK, GoGetSslSamples.Auth)
            .Reply(HttpMethod.Post, ProviderHarness.Path("auth"), HttpStatusCode.OK, GoGetSslSamples.FreshAuth)
            .Reply(HttpMethod.Get, status, HttpStatusCode.OK, GoGetSslSamples.AuthKeyRequired)
            .Reply(HttpMethod.Get, status, HttpStatusCode.OK, GoGetSslSamples.Status(GoGetSslSamples.StatusProcessing, GoGetSslSamples.OrderId));

        var result = await harness.Provider.GetStatusAsync(ProviderHarness.On(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(2, harness.Stub.Count(HttpMethod.Post, ProviderHarness.Path("auth")));
        Assert.Equal(GoGetSslSamples.FreshAuthKey, GoGetSslOrderTests.Query(harness.Stub.Last(HttpMethod.Get, status).Address)["auth_key"]);
    }

    /// <summary>The auth key of one login serves later calls of the same account.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Calls_SameAccount_LogInOnce()
    {
        var harness = new ProviderHarness().WithLogin().WithProcessing(GoGetSslSamples.OrderId);

        await harness.Provider.GetStatusAsync(ProviderHarness.On(), CancellationToken.None);
        await harness.Provider.GetStatusAsync(ProviderHarness.On(), CancellationToken.None);

        Assert.Equal(1, harness.Stub.Count(HttpMethod.Post, ProviderHarness.Path("auth")));
    }

    /// <summary>Refused credentials are AccessDenied for an operation and AuthenticationFailed for the connection test.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Login_Refused_IsAccessDenied()
    {
        var harness = new ProviderHarness();
        harness.Stub.Reply(HttpMethod.Post, ProviderHarness.Path("auth"), HttpStatusCode.OK, GoGetSslSamples.AuthError);

        var status = await harness.Provider.GetStatusAsync(ProviderHarness.On(), CancellationToken.None);
        var test = await harness.Provider.TestServerConnectionAsync(new PanelTestConnectionContext(ProviderHarness.Server()), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, status.Reason);
        Assert.Equal(PanelConnectionOutcome.AuthenticationFailed, test.Outcome);
    }

    /// <summary>When GoGetSSL cannot be reached the status throws, so the order stays pending and is never reported issued.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task GetStatus_Unreachable_Throws()
    {
        var harness = new ProviderHarness().WithLogin();
        harness.Stub.Drop(HttpMethod.Get, ProviderHarness.Path("orders/status/" + GoGetSslSamples.OrderId));

        var thrown = await Assert.ThrowsAsync<GoGetSslApiException>(() => harness.Provider.GetStatusAsync(ProviderHarness.On(), CancellationToken.None));

        Assert.Equal(GoGetSslApiFailureKind.Unreachable, thrown.Kind);
        Assert.DoesNotContain("example.test", thrown.Message, StringComparison.Ordinal);
        Assert.Null(thrown.InnerException);
    }

    /// <summary>A server error and a rate limit are thrown, never turned into an outcome.</summary>
    /// <param name="status">The HTTP status GoGetSSL answers.</param>
    /// <param name="kind">The kind the exception carries.</param>
    /// <returns>A task that completes when the test is done.</returns>
    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, GoGetSslApiFailureKind.ServerError)]
    [InlineData(HttpStatusCode.TooManyRequests, GoGetSslApiFailureKind.RateLimited)]
    public async Task GetStatus_TransientAnswer_Throws(HttpStatusCode status, GoGetSslApiFailureKind kind)
    {
        var harness = new ProviderHarness().WithLogin();
        harness.Stub.Reply(HttpMethod.Get, ProviderHarness.Path("orders/status/" + GoGetSslSamples.OrderId), status, "<html>busy</html>");

        var thrown = await Assert.ThrowsAsync<GoGetSslApiException>(() => harness.Provider.GetStatusAsync(ProviderHarness.On(), CancellationToken.None));

        Assert.Equal(kind, thrown.Kind);
    }

    /// <summary>An unknown status word is thrown, never guessed.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task GetStatus_UnknownStatusWord_Throws()
    {
        var harness = new ProviderHarness().WithLogin();
        harness.Stub.Reply(
            HttpMethod.Get,
            ProviderHarness.Path("orders/status/" + GoGetSslSamples.OrderId),
            HttpStatusCode.OK,
            GoGetSslSamples.Status(GoGetSslSamples.StatusProcessing, GoGetSslSamples.OrderId, status: "issued-maybe"));

        await Assert.ThrowsAsync<GoGetSslApiException>(() => harness.Provider.GetStatusAsync(ProviderHarness.On(), CancellationToken.None));
    }

    /// <summary>
    /// An undocumented vendor error is a refusal; its description, which repeats a caller value, never reaches a log line.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task VendorError_IsRefusedAndItsTextIsNeverLogged()
    {
        var harness = new ProviderHarness().WithLogin().WithOrders(("1300000", "active"));
        harness.Stub.Reply(HttpMethod.Post, ProviderHarness.Path("orders/add_ssl_order"), HttpStatusCode.OK, GoGetSslSamples.UndocumentedError);

        var result = await harness.Provider.OrderAsync(harness.Order(), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.DoesNotContain("not found in this certificate", harness.LoggedText(), StringComparison.Ordinal);
    }

    /// <summary>
    /// Through a full order and a download, no log line holds the API password, the auth key, the CSR, a certificate, the
    /// approver address or the reseller contact.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Secrets_NeverReachALogLine()
    {
        var harness = new ProviderHarness().WithOrderAccepted();
        await harness.Provider.OrderAsync(
            harness.Order(dcv: new CertificateDcvChoice(CertificateDcvMethod.Email, ProviderHarness.Approver), sans: []),
            CancellationToken.None);
        harness.Stub.Clear(HttpMethod.Get, ProviderHarness.Path("orders/status/" + GoGetSslSamples.OrderId));
        harness.WithActive(GoGetSslSamples.OrderId, out _);
        await harness.Provider.DownloadAsync(ProviderHarness.On(), CancellationToken.None);

        var logged = harness.LoggedText();
        Assert.NotEmpty(harness.Log.Entries);
        Assert.DoesNotContain(ProviderHarness.Password, logged, StringComparison.Ordinal);
        Assert.DoesNotContain(GoGetSslSamples.AuthKey, logged, StringComparison.Ordinal);
        Assert.DoesNotContain("CERTIFICATE", logged, StringComparison.Ordinal);
        Assert.DoesNotContain(ProviderHarness.Approver, logged, StringComparison.Ordinal);
        Assert.DoesNotContain(ProviderHarness.ContactEmail, logged, StringComparison.Ordinal);
        Assert.DoesNotContain(ProviderHarness.User, logged, StringComparison.Ordinal);
    }

    /// <summary>A server record for another host, or without SSL, or without a password gets AccessDenied and nothing is sent.</summary>
    /// <param name="host">The host name.</param>
    /// <param name="useSsl">The SSL setting.</param>
    /// <param name="password">The API password.</param>
    /// <returns>A task that completes when the test is done.</returns>
    [Theory]
    [InlineData("api.example.test", true, ProviderHarness.Password)]
    [InlineData("my.gogetssl.com", false, ProviderHarness.Password)]
    [InlineData("my.gogetssl.com", true, null)]
    public async Task UnusableServer_IsAccessDeniedWithoutACall(string host, bool useSsl, string? password)
    {
        var harness = new ProviderHarness();

        var result = await harness.Provider.ListProductsAsync(
            new CertificateCatalogContext(ProviderHarness.Server(host, useSsl, password)),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, result.Reason);
        Assert.Empty(harness.Stub.Requests);
    }
}
