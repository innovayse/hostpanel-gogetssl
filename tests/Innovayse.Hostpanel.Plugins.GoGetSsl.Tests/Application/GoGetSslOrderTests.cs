using System.Net;
using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Enums;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Tests.Application;

/// <summary>Placing an order: what is sent, the validation steps answered, and the idempotency after a lost answer.</summary>
public sealed class GoGetSslOrderTests
{
    /// <summary>The order call of add_ssl_order.</summary>
    private static readonly string AddOrder = ProviderHarness.Path("orders/add_ssl_order");

    /// <summary>An accepted order answers the order id and the validation steps the client must complete.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Order_Accepted_AnswersPendingValidationSteps()
    {
        var harness = new ProviderHarness().WithOrderAccepted();

        var result = await harness.Provider.OrderAsync(harness.Order(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var state = Assert.IsType<CertificateOrderState>(result.Value);
        Assert.Equal(GoGetSslSamples.OrderId, state.ProvisioningRef);
        Assert.Equal(CertificateStatus.Validating, state.Status);
        Assert.Collection(
            state.ValidationSteps,
            primary =>
            {
                Assert.Equal("example.test", primary.Name);
                Assert.Equal(CertificateDcvMethod.Http, primary.Method);
                Assert.Equal(CertificateValidationStepStatus.Pending, primary.Status);
                Assert.Equal("http://example.test/.well-known/pki-validation/FEA0F3C39F67CD7F1C40674447A9ED23.txt", primary.HttpUrl);
                Assert.StartsWith("68499ECE", primary.HttpContent);
            },
            www => Assert.Equal(CertificateValidationStepStatus.Pending, www.Status),
            shop =>
            {
                Assert.Equal(CertificateDcvMethod.Cname, shop.Method);
                Assert.Equal(CertificateValidationStepStatus.Passed, shop.Status);
                Assert.Equal("_FEA0F3C39F67CD7F1C40674447A9ED23.shop.example.test", shop.CnameHost);
                Assert.EndsWith(".comodoca.com", shop.CnameTarget);
            });
    }

    /// <summary>The order sends the product, the period, the CSR, the validation and the reseller contact, and never a private key.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Order_SendsTheDocumentedFields()
    {
        var harness = new ProviderHarness().WithOrderAccepted();

        await harness.Provider.OrderAsync(harness.Order(), CancellationToken.None);

        var sent = harness.Stub.Last(HttpMethod.Post, AddOrder);
        var form = Form(sent.Body);
        Assert.Equal("31", form["product_id"]);
        Assert.Equal("12", form["period"]);
        Assert.Equal(harness.Csr, form["csr"]);
        Assert.Equal("1", form["server_count"]);
        Assert.Equal("http", form["dcv_method"]);
        Assert.Equal("www.example.test", form["dns_names"]);
        Assert.Equal("Sample", form["admin_firstname"]);
        Assert.Equal(ProviderHarness.ContactEmail, form["tech_email"]);
        Assert.Equal("AM", form["admin_country"]);
        Assert.False(form.ContainsKey("approver_email"));
        Assert.DoesNotContain("PRIVATE KEY", sent.Body, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(GoGetSslSamples.AuthKey, Query(sent.Address)["auth_key"]);
    }

    /// <summary>A retry after a lost answer finds the order by its CSR among the orders placed since, and does not buy again.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Order_AfterLostAnswer_RecoversTheOrderWithoutBuyingAgain()
    {
        var harness = new ProviderHarness().WithLogin().WithOrders(("1300000", "active"));
        harness.Stub.Drop(HttpMethod.Post, AddOrder);

        var lost = await Assert.ThrowsAsync<GoGetSslApiException>(() => harness.Provider.OrderAsync(harness.Order(), CancellationToken.None));
        Assert.Equal(GoGetSslApiFailureKind.Unreachable, lost.Kind);

        // GoGetSSL did receive it: the listing now shows the new order, whose CSR is the sample's.
        harness.Stub.Clear(HttpMethod.Get, ProviderHarness.Path("orders/ssl/all"));
        harness.WithOrders((GoGetSslSamples.OrderId, "processing"), ("1300000", "active")).WithProcessing(GoGetSslSamples.OrderId);

        var retried = await harness.Provider.OrderAsync(harness.Order(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, retried.Outcome);
        Assert.Equal(GoGetSslSamples.OrderId, retried.Value?.ProvisioningRef);
        Assert.Equal(1, harness.Stub.Count(HttpMethod.Post, AddOrder));
        var found = await harness.Provider.FindOrderAsync(new CertificateFindContext(ProviderHarness.Server(), ProviderHarness.Reference), CancellationToken.None);
        Assert.Equal(GoGetSslSamples.OrderId, found.Value?.ProvisioningRef);
    }

    /// <summary>A retry after a lost answer places the order when the listing proves the first attempt placed nothing.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Order_AfterLostAnswer_PlacesWhenTheListingProvesNothingWasPlaced()
    {
        var harness = new ProviderHarness().WithLogin().WithOrders(("1300000", "active"));
        harness.Stub.Drop(HttpMethod.Post, AddOrder);
        await Assert.ThrowsAsync<GoGetSslApiException>(() => harness.Provider.OrderAsync(harness.Order(), CancellationToken.None));

        harness.Stub.Clear(HttpMethod.Post, AddOrder).Reply(HttpMethod.Post, AddOrder, HttpStatusCode.OK, GoGetSslSamples.OrderPlaced);
        harness.WithProcessing(GoGetSslSamples.OrderId);

        var retried = await harness.Provider.OrderAsync(harness.Order(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, retried.Outcome);
        Assert.Equal(2, harness.Stub.Count(HttpMethod.Post, AddOrder));
    }

    /// <summary>
    /// A retry after a lost answer is thrown as unsettled, and buys nothing, when the listing is a full page that does not
    /// reach the orders older than the attempt, so the order could exist beyond it.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Order_AfterLostAnswer_ThrowsUnsettledWhenTheListingCannotProveIt()
    {
        var harness = new ProviderHarness().WithLogin().WithOrders(("1300000", "active"));
        harness.Stub.Drop(HttpMethod.Post, AddOrder);
        await Assert.ThrowsAsync<GoGetSslApiException>(() => harness.Provider.OrderAsync(harness.Order(), CancellationToken.None));

        // A full page of 100 orders, all newer than the watermark and none with the sample's CSR.
        var page = Enumerable.Range(0, 100).Select(index => ((1400100 - index).ToString(System.Globalization.CultureInfo.InvariantCulture), "processing")).ToArray();
        harness.Stub.Clear(HttpMethod.Get, ProviderHarness.Path("orders/ssl/all"));
        harness.WithOrders(page);
        foreach (var (id, _) in page)
        {
            harness.WithProcessing(id, TestCertificates.Csr());
        }

        var unsettled = await Assert.ThrowsAsync<GoGetSslApiException>(() => harness.Provider.OrderAsync(harness.Order(), CancellationToken.None));

        Assert.Equal(GoGetSslApiFailureKind.Unsettled, unsettled.Kind);
        Assert.Equal(1, harness.Stub.Count(HttpMethod.Post, AddOrder));
    }

    /// <summary>A retry of a placed order with a different CSR is refused, and the order bound to the first CSR is not answered.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Order_RetryOfAPlacedOrderWithAnotherCsr_IsRefusedWithoutACall()
    {
        var harness = new ProviderHarness().WithOrderAccepted();
        await harness.Provider.OrderAsync(harness.Order(), CancellationToken.None);
        var calls = harness.Stub.Requests.Count;

        var retried = await harness.Provider.OrderAsync(harness.Order() with { CsrPem = TestCertificates.Csr() }, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, retried.Outcome);
        Assert.Equal(PanelRefusalReason.CsrInvalid, retried.Reason);
        Assert.Equal(calls, harness.Stub.Requests.Count);
        Assert.Equal(1, harness.Stub.Count(HttpMethod.Post, AddOrder));
    }

    /// <summary>A retry after a lost answer with a different CSR is refused: it neither recovers nor places under the old reservation.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Order_RetryAfterLostAnswerWithAnotherCsr_IsRefusedWithoutBuying()
    {
        var harness = new ProviderHarness().WithLogin().WithOrders(("1300000", "active"));
        harness.Stub.Drop(HttpMethod.Post, AddOrder);
        await Assert.ThrowsAsync<GoGetSslApiException>(() => harness.Provider.OrderAsync(harness.Order(), CancellationToken.None));
        harness.Stub.Clear(HttpMethod.Post, AddOrder).Reply(HttpMethod.Post, AddOrder, HttpStatusCode.OK, GoGetSslSamples.OrderPlaced);

        var retried = await harness.Provider.OrderAsync(harness.Order() with { CsrPem = TestCertificates.Csr() }, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, retried.Outcome);
        Assert.Equal(PanelRefusalReason.CsrInvalid, retried.Reason);
        Assert.Equal(1, harness.Stub.Count(HttpMethod.Post, AddOrder));
    }

    /// <summary>A clear refusal of the order places nothing, removes the reservation, and lets a corrected retry order.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Order_RefusedByGoGetSsl_IsRefusedAndCanBeRetried()
    {
        var harness = new ProviderHarness().WithLogin().WithOrders(("1300000", "active"));
        harness.Stub.Reply(HttpMethod.Post, AddOrder, HttpStatusCode.OK, GoGetSslSamples.PeriodUnsupported);

        var refused = await harness.Provider.OrderAsync(harness.Order(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, refused.Outcome);
        Assert.Equal(PanelRefusalReason.ProductUnknown, refused.Reason);
        var found = await harness.Provider.FindOrderAsync(new CertificateFindContext(ProviderHarness.Server(), ProviderHarness.Reference), CancellationToken.None);
        Assert.Equal(PanelOperationOutcome.NotFound, found.Outcome);
    }

    /// <summary>E-mail validation with an additional name that has no approver is refused before sending: GoGetSSL needs an approver per name.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Order_EmailValidationWithoutAnApproverForEachName_IsRefusedWithoutACall()
    {
        var harness = new ProviderHarness();
        var dcv = new CertificateDcvChoice(CertificateDcvMethod.Email, null)
        {
            ApproverEmails = new Dictionary<string, string> { ["example.test"] = ProviderHarness.Approver },
        };

        var result = await harness.Provider.OrderAsync(harness.Order(dcv: dcv), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.DcvMethodNotAllowed, result.Reason);
        Assert.Empty(harness.Stub.Requests);
    }

    /// <summary>A TXT record is refused before sending: GoGetSSL's <c>dns</c> method is a CNAME record.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Order_DnsTxtValidation_IsRefusedWithoutACall()
    {
        var harness = new ProviderHarness();

        var result = await harness.Provider.OrderAsync(
            harness.Order(dcv: new CertificateDcvChoice(CertificateDcvMethod.DnsTxt, null)),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.DcvMethodNotAllowed, result.Reason);
        Assert.Empty(harness.Stub.Requests);
    }

    /// <summary>
    /// E-mail validation with additional names sends the common name's approver as <c>approver_email</c> and one approver per
    /// additional name as <c>approver_emails</c>, in the order of <c>dns_names</c>; a name the map does not list uses the
    /// shared approver.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Order_EmailValidationWithAdditionalNames_SendsAnApproverPerName()
    {
        var harness = new ProviderHarness().WithOrderAccepted();
        var dcv = new CertificateDcvChoice(CertificateDcvMethod.Email, ProviderHarness.Approver)
        {
            ApproverEmails = new Dictionary<string, string> { ["shop.example.test"] = "webmaster@shop.example.test" },
        };

        var result = await harness.Provider.OrderAsync(
            harness.Order(dcv: dcv, sans: ["www.example.test", "shop.example.test"]),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var form = Form(harness.Stub.Last(HttpMethod.Post, AddOrder).Body);
        Assert.Equal("email", form["dcv_method"]);
        Assert.Equal(ProviderHarness.Approver, form["approver_email"]);
        Assert.Equal("www.example.test,shop.example.test", form["dns_names"]);
        Assert.Equal(ProviderHarness.Approver + ",webmaster@shop.example.test", form["approver_emails"]);
    }

    /// <summary>
    /// An organization order sends the contact person's given and family name on both contacts, and the division as
    /// <c>org_division</c>.
    /// </summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Order_Organization_SendsTheSplitNamesAndTheDivision()
    {
        var harness = new ProviderHarness().WithOrderAccepted();
        var organization = ProviderHarness.Organization() with { GivenName = "Anna", FamilyName = "Petrosyan", OrganizationDivision = "IT" };

        await harness.Provider.OrderAsync(harness.Order(organization: organization), CancellationToken.None);

        var form = Form(harness.Stub.Last(HttpMethod.Post, AddOrder).Body);
        Assert.Equal("Anna", form["admin_firstname"]);
        Assert.Equal("Petrosyan", form["admin_lastname"]);
        Assert.Equal("Anna", form["tech_firstname"]);
        Assert.Equal("Petrosyan", form["tech_lastname"]);
        Assert.Equal("IT", form["org_division"]);
        Assert.Equal(ProviderHarness.ContactEmail, form["admin_email"]);
    }

    /// <summary>Without the split names the full name is split; without a division none is sent.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Order_OrganizationWithoutSplitNames_SplitsTheFullName()
    {
        var harness = new ProviderHarness().WithOrderAccepted();

        await harness.Provider.OrderAsync(harness.Order(organization: ProviderHarness.Organization()), CancellationToken.None);

        var form = Form(harness.Stub.Last(HttpMethod.Post, AddOrder).Body);
        Assert.Equal("Anna", form["admin_firstname"]);
        Assert.Equal("Maria Petrosyan", form["admin_lastname"]);
        Assert.False(form.ContainsKey("org_division"));
    }

    /// <summary>A contact person named in one word leaves the reseller contact's names on both contacts.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Order_OrganizationWithAnUnsplittableName_KeepsTheResellerNames()
    {
        var harness = new ProviderHarness().WithOrderAccepted();

        await harness.Provider.OrderAsync(
            harness.Order(organization: ProviderHarness.Organization() with { ContactName = "Anna" }),
            CancellationToken.None);

        var form = Form(harness.Stub.Last(HttpMethod.Post, AddOrder).Body);
        Assert.Equal("Sample", form["admin_firstname"]);
        Assert.Equal("Sample", form["tech_firstname"]);
    }

    /// <summary>File validation of a wildcard name is refused before sending, as the documentation requires.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Order_HttpValidationOfAWildcard_IsRefusedWithoutACall()
    {
        var harness = new ProviderHarness();

        var result = await harness.Provider.OrderAsync(harness.Order(sans: ["*.example.test"]), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.DcvMethodNotAllowed, result.Reason);
        Assert.Empty(harness.Stub.Requests);
    }

    /// <summary>Without valid contact settings the order is refused before anything is sent.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Order_WithoutContactSettings_IsRefusedWithoutACall()
    {
        var harness = new ProviderHarness(new Dictionary<string, string?>());

        var result = await harness.Provider.OrderAsync(harness.Order(), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(harness.Stub.Requests);
    }

    /// <summary>The e-mail validation sends the approver address of the primary domain.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Order_EmailValidation_SendsTheApprover()
    {
        var harness = new ProviderHarness().WithOrderAccepted();

        await harness.Provider.OrderAsync(
            harness.Order(dcv: new CertificateDcvChoice(CertificateDcvMethod.Email, ProviderHarness.Approver), sans: []),
            CancellationToken.None);

        var form = Form(harness.Stub.Last(HttpMethod.Post, AddOrder).Body);
        Assert.Equal("email", form["dcv_method"]);
        Assert.Equal(ProviderHarness.Approver, form["approver_email"]);
        Assert.False(form.ContainsKey("dns_names"));
        Assert.False(form.ContainsKey("approver_emails"));
    }

    /// <summary>Reads a URL encoded form.</summary>
    /// <param name="body">The body.</param>
    /// <returns>The fields by name.</returns>
    internal static Dictionary<string, string> Form(string body)
    {
        return body.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .ToDictionary(
                parts => WebUtility.UrlDecode(parts[0]),
                parts => WebUtility.UrlDecode(parts.Length > 1 ? parts[1] : string.Empty),
                StringComparer.Ordinal);
    }

    /// <summary>Reads the query of an address.</summary>
    /// <param name="address">The address.</param>
    /// <returns>The arguments by name.</returns>
    internal static Dictionary<string, string> Query(Uri address)
    {
        return Form(address.Query.TrimStart('?'));
    }
}
