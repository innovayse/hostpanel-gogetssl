using System.Net;
using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Tests.Application;

/// <summary>The operations on an order the host holds: status, download, reissue, cancel and revoke.</summary>
public sealed class GoGetSslCertificateTests
{
    /// <summary>A processing order is Validating with its pending steps, never Issued.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task GetStatus_PendingValidation_IsValidating()
    {
        var harness = new ProviderHarness().WithLogin().WithProcessing(GoGetSslSamples.OrderId);

        var result = await harness.Provider.GetStatusAsync(ProviderHarness.On(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(CertificateStatus.Validating, result.Value?.Status);
        Assert.Contains(result.Value!.ValidationSteps, step => step.Status == CertificateValidationStepStatus.Pending);
    }

    /// <summary>An active order with its certificate is Issued, with the end of validity read from the certificate.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task GetStatus_Active_IsIssuedWithNotAfter()
    {
        var harness = new ProviderHarness().WithLogin().WithActive(GoGetSslSamples.OrderId, out _);

        var result = await harness.Provider.GetStatusAsync(ProviderHarness.On(), CancellationToken.None);

        Assert.Equal(CertificateStatus.Issued, result.Value?.Status);
        Assert.Equal(TestCertificates.NotAfter, result.Value?.NotAfter);
    }

    /// <summary>An order that says active but carries no certificate is not reported as issued.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task GetStatus_ActiveWithoutCertificate_IsNotIssued()
    {
        var harness = new ProviderHarness().WithLogin();
        harness.Stub.Reply(
            HttpMethod.Get,
            ProviderHarness.Path("orders/status/" + GoGetSslSamples.OrderId),
            HttpStatusCode.OK,
            GoGetSslSamples.Status(GoGetSslSamples.StatusActive, GoGetSslSamples.OrderId));

        var result = await harness.Provider.GetStatusAsync(ProviderHarness.On(), CancellationToken.None);

        Assert.Equal(CertificateStatus.Pending, result.Value?.Status);
    }

    /// <summary>A provisioning reference that is not an order id is NotFound without a call.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task GetStatus_ReferenceIsNotAnOrderId_IsNotFoundWithoutACall()
    {
        var harness = new ProviderHarness();

        var result = await harness.Provider.GetStatusAsync(ProviderHarness.On("../account"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
        Assert.Empty(harness.Stub.Requests);
    }

    /// <summary>The download answers the leaf, the chain, the serial and the validity of the certificate.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Download_Issued_AnswersCertificateAndChain()
    {
        var harness = new ProviderHarness().WithLogin().WithActive(GoGetSslSamples.OrderId, out var serial);

        var result = await harness.Provider.DownloadAsync(ProviderHarness.On(), CancellationToken.None);

        var certificate = Assert.IsType<IssuedCertificate>(result.Value);
        Assert.Equal(serial, certificate.SerialNumber);
        Assert.Equal(TestCertificates.NotBefore, certificate.NotBefore);
        Assert.Equal(TestCertificates.NotAfter, certificate.NotAfter);
        Assert.StartsWith("-----BEGIN CERTIFICATE-----", certificate.ChainPem);
    }

    /// <summary>A reissue of an issued order sends the new CSR and answers the order in reissue.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Reissue_Issued_SendsTheNewCsr()
    {
        var harness = new ProviderHarness().WithLogin().WithActive(GoGetSslSamples.OrderId, out _);
        var path = ProviderHarness.Path("orders/ssl/reissue/" + GoGetSslSamples.OrderId);
        harness.Stub.Reply(HttpMethod.Post, path, HttpStatusCode.OK, GoGetSslSamples.Reissued)
            .Reply(
                HttpMethod.Get,
                ProviderHarness.Path("orders/status/" + GoGetSslSamples.OrderId),
                HttpStatusCode.OK,
                GoGetSslSamples.Status(GoGetSslSamples.StatusProcessing, GoGetSslSamples.OrderId, status: "reissue"));
        var csr = TestCertificates.Csr();

        var result = await harness.Provider.ReissueAsync(
            new CertificateReissueContext(ProviderHarness.Server(), new PanelService(42, GoGetSslSamples.OrderId), csr, "example.test", [], new CertificateDcvChoice(CertificateDcvMethod.Cname, null)),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(CertificateStatus.Validating, result.Value?.Status);
        var form = GoGetSslOrderTests.Form(harness.Stub.Last(HttpMethod.Post, path).Body);
        Assert.Equal(csr, form["csr"]);
        Assert.Equal("dns", form["dcv_method"]);
    }

    /// <summary>
    /// A reissue GoGetSSL accepted whose status read afterwards cannot reach GoGetSSL still answers the order as Validating,
    /// so the host never repeats a reissue that already started.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Reissue_AcceptedButReadFails_AnswersValidatingAndDoesNotThrow()
    {
        var harness = new ProviderHarness().WithLogin().WithActive(GoGetSslSamples.OrderId, out _);
        var path = ProviderHarness.Path("orders/ssl/reissue/" + GoGetSslSamples.OrderId);
        harness.Stub.Reply(HttpMethod.Post, path, HttpStatusCode.OK, GoGetSslSamples.Reissued)
            .Drop(HttpMethod.Get, ProviderHarness.Path("orders/status/" + GoGetSslSamples.OrderId));

        var result = await harness.Provider.ReissueAsync(
            new CertificateReissueContext(ProviderHarness.Server(), new PanelService(42, GoGetSslSamples.OrderId), TestCertificates.Csr(), "example.test", [], new CertificateDcvChoice(CertificateDcvMethod.Cname, null)),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(CertificateStatus.Validating, result.Value?.Status);
        Assert.Equal(1, harness.Stub.Count(HttpMethod.Post, path));
    }

    /// <summary>A reissue by TXT record is refused without a call, because GoGetSSL documents no TXT method.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Reissue_DnsTxtValidation_IsRefusedWithoutACall()
    {
        var harness = new ProviderHarness().WithLogin();

        var result = await harness.Provider.ReissueAsync(
            new CertificateReissueContext(ProviderHarness.Server(), new PanelService(42, GoGetSslSamples.OrderId), harness.Csr, "example.test", [], new CertificateDcvChoice(CertificateDcvMethod.DnsTxt, null)),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.DcvMethodNotAllowed, result.Reason);
        Assert.Empty(harness.Stub.Requests);
    }

    /// <summary>A reissue by e-mail sends the approver of each name, the per-name map taking precedence.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Reissue_EmailValidationWithAdditionalNames_SendsAnApproverPerName()
    {
        var harness = new ProviderHarness().WithLogin().WithActive(GoGetSslSamples.OrderId, out _);
        var path = ProviderHarness.Path("orders/ssl/reissue/" + GoGetSslSamples.OrderId);
        harness.Stub.Reply(HttpMethod.Post, path, HttpStatusCode.OK, GoGetSslSamples.Reissued)
            .Reply(
                HttpMethod.Get,
                ProviderHarness.Path("orders/status/" + GoGetSslSamples.OrderId),
                HttpStatusCode.OK,
                GoGetSslSamples.Status(GoGetSslSamples.StatusProcessing, GoGetSslSamples.OrderId, status: "reissue"));
        var dcv = new CertificateDcvChoice(CertificateDcvMethod.Email, ProviderHarness.Approver)
        {
            ApproverEmails = new Dictionary<string, string> { ["shop.example.test"] = "webmaster@shop.example.test" },
        };

        var result = await harness.Provider.ReissueAsync(
            new CertificateReissueContext(ProviderHarness.Server(), new PanelService(42, GoGetSslSamples.OrderId), TestCertificates.Csr(), "example.test", ["www.example.test", "shop.example.test"], dcv),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var form = GoGetSslOrderTests.Form(harness.Stub.Last(HttpMethod.Post, path).Body);
        Assert.Equal(ProviderHarness.Approver, form["approver_email"]);
        Assert.Equal("www.example.test,shop.example.test", form["dns_names"]);
        Assert.Equal(ProviderHarness.Approver + ",webmaster@shop.example.test", form["approver_emails"]);
    }

    /// <summary>A reissue with a CSR that has no body is refused as CsrInvalid without a call.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Reissue_EmptyCsr_IsRefusedWithoutACall()
    {
        var harness = new ProviderHarness().WithLogin();

        var result = await harness.Provider.ReissueAsync(
            new CertificateReissueContext(ProviderHarness.Server(), new PanelService(42, GoGetSslSamples.OrderId), " ", "example.test", [], new CertificateDcvChoice(CertificateDcvMethod.Cname, null)),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.CsrInvalid, result.Reason);
        Assert.Empty(harness.Stub.Requests);
    }

    /// <summary>A reissue of an order that is not issued yet is refused without sending it.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Reissue_NotIssued_IsRefused()
    {
        var harness = new ProviderHarness().WithLogin().WithProcessing(GoGetSslSamples.OrderId);

        var result = await harness.Provider.ReissueAsync(
            new CertificateReissueContext(ProviderHarness.Server(), new PanelService(42, GoGetSslSamples.OrderId), harness.Csr, "example.test", [], new CertificateDcvChoice(CertificateDcvMethod.Cname, null)),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.NotIssuedYet, result.Reason);
        Assert.Equal(0, harness.Stub.Count(HttpMethod.Post, ProviderHarness.Path("orders/ssl/reissue/" + GoGetSslSamples.OrderId)));
    }

    /// <summary>A cancel of an order already cancelled answers AlreadyApplied without a request.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Cancel_AlreadyCancelled_IsAlreadyApplied()
    {
        var harness = new ProviderHarness().WithLogin();
        harness.Stub.Reply(
            HttpMethod.Get,
            ProviderHarness.Path("orders/status/" + GoGetSslSamples.OrderId),
            HttpStatusCode.OK,
            GoGetSslSamples.Status(GoGetSslSamples.StatusProcessing, GoGetSslSamples.OrderId, status: "cancelled"));

        var result = await harness.Provider.CancelAsync(ProviderHarness.Action(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(0, harness.Stub.Count(HttpMethod.Post, ProviderHarness.Path("orders/cancel_ssl_order/")));
    }

    /// <summary>An issued certificate is not cancelled: the host decides whether to revoke.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Cancel_Issued_IsRefused()
    {
        var harness = new ProviderHarness().WithLogin().WithActive(GoGetSslSamples.OrderId, out _);

        var result = await harness.Provider.CancelAsync(ProviderHarness.Action(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
    }

    /// <summary>GoGetSSL has no revocation call, so a revoke answers NotSupported and sends nothing.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Revoke_IsNotSupported()
    {
        var harness = new ProviderHarness();

        var result = await harness.Provider.RevokeAsync(ProviderHarness.Action(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotSupported, result.Outcome);
        Assert.Empty(harness.Stub.Requests);
    }
}
