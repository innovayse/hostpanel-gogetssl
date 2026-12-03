using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Enums;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Tests.Domain;

/// <summary>The pure rules: error codes, status words, order ids, CSR fingerprints, CNAME records, placements and the contact.</summary>
public sealed class GoGetSslDomainRulesTests
{
    /// <summary>Each documented error message maps to its failure, and anything else is Other.</summary>
    /// <param name="message">The message member.</param>
    /// <param name="expected">The failure.</param>
    [Theory]
    [InlineData("Auth key required for this method", GoGetSslFailure.AuthenticationRequired)]
    [InlineData("Wrong username/password", GoGetSslFailure.AuthenticationFailed)]
    [InlineData("Order not found.", GoGetSslFailure.NotFound)]
    [InlineData("120", GoGetSslFailure.NotFound)]
    [InlineData("106", GoGetSslFailure.ProductUnknown)]
    [InlineData("Valid product ID is required", GoGetSslFailure.ProductUnknown)]
    [InlineData("CSR is invalid", GoGetSslFailure.CsrInvalid)]
    [InlineData("122", GoGetSslFailure.NotReissuable)]
    [InlineData("order not found.", GoGetSslFailure.Other)]
    [InlineData(null, GoGetSslFailure.Other)]
    public void Errors_Classify_MatchesDocumentedValuesExactly(string? message, GoGetSslFailure expected)
    {
        Assert.Equal(expected, GoGetSslErrors.Classify(message));
    }

    /// <summary>Each documented status word maps to the host's status; active is issued only with a certificate.</summary>
    /// <param name="word">The status word.</param>
    /// <param name="hasCertificate">Whether the answer carries a certificate.</param>
    /// <param name="expected">The status.</param>
    [Theory]
    [InlineData("active", true, CertificateStatus.Issued)]
    [InlineData("active", false, CertificateStatus.Pending)]
    [InlineData("processing", false, CertificateStatus.Validating)]
    [InlineData("reissue", true, CertificateStatus.Validating)]
    [InlineData("unpaid", false, CertificateStatus.Pending)]
    [InlineData("new_order", false, CertificateStatus.Pending)]
    [InlineData("rejected", false, CertificateStatus.Rejected)]
    [InlineData("cancelled", false, CertificateStatus.Cancelled)]
    [InlineData("expired", true, CertificateStatus.Expired)]
    [InlineData("revoked", true, CertificateStatus.Revoked)]
    public void OrderStatuses_ToStatus_MapsDocumentedWords(string word, bool hasCertificate, CertificateStatus expected)
    {
        Assert.Equal(expected, GoGetSslOrderStatuses.ToStatus(word, hasCertificate));
    }

    /// <summary>A status word the documentation does not list is thrown, in any case.</summary>
    /// <param name="word">The word.</param>
    [Theory]
    [InlineData("Active")]
    [InlineData("issued")]
    [InlineData(null)]
    public void OrderStatuses_UnknownWord_Throws(string? word)
    {
        Assert.Throws<GoGetSslApiException>(() => GoGetSslOrderStatuses.ToStatus(word, true));
    }

    /// <summary>Only 1 to 18 ASCII digits are an order id.</summary>
    /// <param name="value">The text.</param>
    /// <param name="expected">Whether it is an order id.</param>
    [Theory]
    [InlineData("1332864", true)]
    [InlineData("0", true)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("12a", false)]
    [InlineData("../1", false)]
    [InlineData("1234567890123456789", false)]
    public void OrderIds_IsValid_AcceptsDigitsOnly(string? value, bool expected)
    {
        Assert.Equal(expected, GoGetSslOrderIds.IsValid(value));
    }

    /// <summary>Order ids compare as numbers, not as text.</summary>
    [Fact]
    public void OrderIds_IsNewer_ComparesNumbers()
    {
        Assert.True(GoGetSslOrderIds.IsNewer("10000000", "9999999"));
        Assert.False(GoGetSslOrderIds.IsNewer("9999999", "10000000"));
        Assert.False(GoGetSslOrderIds.IsNewer("5", "5"));
    }

    /// <summary>The fingerprint of a CSR ignores line endings and is different for another CSR.</summary>
    [Fact]
    public void Csr_Fingerprint_IgnoresLineEndingsAndIdentifiesTheCsr()
    {
        var csr = TestCertificates.Csr();

        var plain = GoGetSslCsr.Fingerprint(csr);

        Assert.NotNull(plain);
        Assert.Equal(plain, GoGetSslCsr.Fingerprint(csr.Replace("\n", "\r\n", StringComparison.Ordinal)));
        Assert.NotEqual(plain, GoGetSslCsr.Fingerprint(TestCertificates.Csr()));
        Assert.Null(GoGetSslCsr.Fingerprint("-----BEGIN CERTIFICATE REQUEST-----\n-----END CERTIFICATE REQUEST-----"));
    }

    /// <summary>A documented CNAME record text splits into host and target; anything else is not a record.</summary>
    [Fact]
    public void CnameRecord_TryParse_ReadsTheDocumentedForm()
    {
        var record = GoGetSslCnameRecord.TryParse("_0D9B5DFA.example.test CNAME 78bf3e.r5722.comodoca.com");

        Assert.Equal(new GoGetSslCnameRecord("_0D9B5DFA.example.test", "78bf3e.r5722.comodoca.com"), record);
        Assert.Null(GoGetSslCnameRecord.TryParse("_0D9B5DFA.example.test TXT value"));
        Assert.Null(GoGetSslCnameRecord.TryParse(null));
    }

    /// <summary>A placement may have sent only orders newer than its watermark, and matches only its own CSR, name and not the renewed order.</summary>
    [Fact]
    public void Placement_MayHaveSentAndMatches_FollowWatermarkAndCsr()
    {
        var placement = GoGetSslPlacement.Reserve("fp", "example.test", "1300000", "1300000");
        var steps = Array.Empty<CertificateValidationStep>();

        Assert.True(placement.MayHaveSent("1300001"));
        Assert.False(placement.MayHaveSent("1300000"));
        Assert.True(placement.Matches(new GoGetSslOrder("1300001", "processing", "EXAMPLE.test", "fp", null, null, steps)));
        Assert.False(placement.Matches(new GoGetSslOrder("1300001", "processing", "example.test", "other", null, null, steps)));
        Assert.False(placement.Matches(new GoGetSslOrder("1300000", "active", "example.test", "fp", null, null, steps)));
        Assert.Equal(GoGetSslPlacementState.Placed, placement.Complete("1300001").State);
    }

    /// <summary>The contact is built from complete settings, refused when one is missing or malformed, and prints its personal data masked.</summary>
    [Fact]
    public void Contact_TryCreate_ValidatesAndMasks()
    {
        var settings = ProviderHarness.CompleteSettings();

        var contact = GoGetSslContact.TryCreate(key => settings[key]);

        Assert.NotNull(contact);
        Assert.DoesNotContain(ProviderHarness.ContactEmail, contact.ToString(), StringComparison.Ordinal);
        settings[GoGetSslConfigKeys.ContactCountry] = "Armenia";
        Assert.Null(GoGetSslContact.TryCreate(key => settings[key]));
        settings[GoGetSslConfigKeys.ContactCountry] = "AM";
        settings[GoGetSslConfigKeys.ContactPhone] = "call me";
        Assert.Null(GoGetSslContact.TryCreate(key => settings[key]));
    }

    /// <summary>The order form prints the CSR and the approver masked.</summary>
    [Fact]
    public void OrderForm_PrintsCsrAndApproverMasked()
    {
        var settings = ProviderHarness.CompleteSettings();
        var contact = GoGetSslContact.TryCreate(key => settings[key])!;
        var csr = TestCertificates.Csr();

        var printed = new GoGetSslOrderForm("31", 12, csr, "email", ProviderHarness.Approver, ["www.example.test"], ["san-approver@example.test"], contact, null).ToString();

        Assert.DoesNotContain("CERTIFICATE REQUEST", printed, StringComparison.Ordinal);
        Assert.DoesNotContain(ProviderHarness.Approver, printed, StringComparison.Ordinal);
        Assert.DoesNotContain("san-approver@example.test", printed, StringComparison.Ordinal);
    }

    /// <summary>The contact person's given and family name are used when both are set.</summary>
    [Fact]
    public void ContactNames_GivenAndFamilyName_ArePreferred()
    {
        var organization = ProviderHarness.Organization() with { GivenName = " Anna ", FamilyName = " Petrosyan-Hakobyan " };

        var names = GoGetSslContactNames.TryFrom(organization);

        Assert.Equal(new GoGetSslContactNames("Anna", "Petrosyan-Hakobyan"), names);
    }

    /// <summary>Without both parts, the full name is split at its first white space.</summary>
    [Fact]
    public void ContactNames_WithoutBothParts_SplitsTheFullName()
    {
        var organization = ProviderHarness.Organization() with { GivenName = "Anna", FamilyName = null };

        var names = GoGetSslContactNames.TryFrom(organization);

        Assert.Equal(new GoGetSslContactNames("Anna", "Maria Petrosyan"), names);
    }

    /// <summary>A full name of one word, or a part longer than the API allows, gives no names.</summary>
    /// <param name="given">The given name.</param>
    /// <param name="family">The family name.</param>
    /// <param name="full">The full name.</param>
    [Theory]
    [InlineData(null, null, "Anna")]
    [InlineData(null, null, "   ")]
    [InlineData("Anna", " ", "Anna")]
    public void ContactNames_Unsplittable_AreNull(string? given, string? family, string full)
    {
        var organization = ProviderHarness.Organization() with { ContactName = full, GivenName = given, FamilyName = family };

        Assert.Null(GoGetSslContactNames.TryFrom(organization));
    }

    /// <summary>A part longer than 100 characters gives no names.</summary>
    [Fact]
    public void ContactNames_TooLong_AreNull()
    {
        var organization = ProviderHarness.Organization() with { GivenName = new string('a', 101), FamilyName = "Petrosyan" };

        Assert.Null(GoGetSslContactNames.TryFrom(organization));
    }

    /// <summary>The names print masked.</summary>
    [Fact]
    public void ContactNames_PrintMasked()
    {
        var printed = new GoGetSslContactNames("Anna", "Petrosyan").ToString();

        Assert.DoesNotContain("Anna", printed, StringComparison.Ordinal);
        Assert.DoesNotContain("Petrosyan", printed, StringComparison.Ordinal);
    }

    /// <summary>A TXT record has no GoGetSSL word: its <c>dns</c> method is a CNAME record.</summary>
    [Fact]
    public void DcvMethods_DnsTxt_HasNoWord()
    {
        Assert.Equal("dns", GoGetSslDcvMethods.ToWire(CertificateDcvMethod.Cname));
        Assert.Throws<ArgumentOutOfRangeException>(() => GoGetSslDcvMethods.ToWire(CertificateDcvMethod.DnsTxt));
    }

    /// <summary>A certificate answer that holds a private key, or more than one leaf, is never passed on.</summary>
    [Fact]
    public void Certificates_Read_RefusesPrivateKeysAndMultipleLeaves()
    {
        var leaf = TestCertificates.Leaf(out _);

        Assert.Throws<GoGetSslApiException>(() => GoGetSslCertificates.Read(leaf + "\n-----BEGIN PRIVATE KEY-----\nAAAA\n-----END PRIVATE KEY-----", null));
        Assert.Throws<GoGetSslApiException>(() => GoGetSslCertificates.Read(leaf + "\n" + TestCertificates.Intermediate(), null));
    }
}
