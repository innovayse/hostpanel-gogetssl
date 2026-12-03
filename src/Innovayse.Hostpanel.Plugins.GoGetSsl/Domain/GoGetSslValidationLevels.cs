using Hostpanel.Sdk.Plugins.Enums;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;

/// <summary>The <c>product_type</c> words of the product listing and the host's validation levels.</summary>
public static class GoGetSslValidationLevels
{
    /// <summary>Domain validation.</summary>
    public const string Domain = "domain_validation";

    /// <summary>Organization (business) validation.</summary>
    public const string Business = "business_validation";

    /// <summary>Extended validation.</summary>
    public const string Extended = "extended_validation";

    /// <summary>Reads a product type.</summary>
    /// <param name="word">The word.</param>
    /// <returns>The level, or <see langword="null"/> for a word the documentation does not list.</returns>
    public static CertificateValidationLevel? FromWire(string? word)
    {
        return word switch
        {
            Domain => CertificateValidationLevel.Domain,
            Business => CertificateValidationLevel.Organization,
            Extended => CertificateValidationLevel.Extended,
            _ => null,
        };
    }
}
