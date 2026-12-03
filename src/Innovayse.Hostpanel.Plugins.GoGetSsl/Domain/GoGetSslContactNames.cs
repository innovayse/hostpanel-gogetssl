using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;

/// <summary>
/// The first and last name of an organization's contact person, as GoGetSSL takes them on the administrative and technical
/// contacts (<c>admin_firstname</c>, <c>admin_lastname</c>, <c>tech_*</c>). Both are personal data and print masked.
/// </summary>
/// <param name="FirstName">First name, 1 to 100 characters.</param>
/// <param name="LastName">Last name, 1 to 100 characters.</param>
public sealed partial record GoGetSslContactNames(
    [property: SecretMember] string FirstName,
    [property: SecretMember] string LastName)
{
    /// <summary>The most characters of a name, as the API documents it.</summary>
    private const int MaxNameLength = 100;

    /// <summary>
    /// Reads the contact person's name in parts: <see cref="CertificateOrganizationContact.GivenName"/> and
    /// <see cref="CertificateOrganizationContact.FamilyName"/> when both are set, otherwise
    /// <see cref="CertificateOrganizationContact.ContactName"/> split at its first white space.
    /// </summary>
    /// <param name="organization">The organization of the order.</param>
    /// <returns>The names, or <see langword="null"/> when neither form gives two parts that fit the documented length.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="organization"/> is <see langword="null"/>.</exception>
    public static GoGetSslContactNames? TryFrom(CertificateOrganizationContact organization)
    {
        ArgumentNullException.ThrowIfNull(organization);
        if (!string.IsNullOrWhiteSpace(organization.GivenName) && !string.IsNullOrWhiteSpace(organization.FamilyName))
        {
            return Fit(organization.GivenName.Trim(), organization.FamilyName.Trim());
        }

        var full = organization.ContactName?.Trim() ?? string.Empty;
        var space = full.IndexOfAny([' ', '\t']);
        return space > 0 ? Fit(full[..space], full[(space + 1)..].Trim()) : null;
    }

    /// <summary>Builds the names when both fit the documented length.</summary>
    /// <param name="firstName">The first name, trimmed.</param>
    /// <param name="lastName">The last name, trimmed.</param>
    /// <returns>The names, or <see langword="null"/>.</returns>
    private static GoGetSslContactNames? Fit(string firstName, string lastName)
    {
        return firstName.Length is > 0 and <= MaxNameLength && lastName.Length is > 0 and <= MaxNameLength
            ? new GoGetSslContactNames(firstName, lastName)
            : null;
    }
}
