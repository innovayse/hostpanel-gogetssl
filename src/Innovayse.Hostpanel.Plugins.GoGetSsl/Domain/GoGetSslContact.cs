using System.Text.RegularExpressions;
using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;

/// <summary>
/// The reseller's administrative and technical contact, which GoGetSSL requires on every order whatever its validation
/// level. It comes from the plugin settings, never from the client. The name, e-mail and phone are personal data and print
/// masked.
/// </summary>
/// <param name="FirstName">First name, 1 to 100 characters.</param>
/// <param name="LastName">Last name, 1 to 100 characters.</param>
/// <param name="Title">Job title, 2 to 100 characters.</param>
/// <param name="Email">E-mail address, at most 200 characters.</param>
/// <param name="Phone">Phone number, 5 to 20 characters of digits, a leading <c>+</c>, spaces, dots and hyphens.</param>
/// <param name="City">City.</param>
/// <param name="CountryCode">ISO 3166-1 alpha-2 country code, upper case.</param>
public sealed partial record GoGetSslContact(
    [property: SecretMember] string FirstName,
    [property: SecretMember] string LastName,
    string Title,
    [property: SecretMember] string Email,
    [property: SecretMember] string Phone,
    string City,
    string CountryCode)
{
    /// <summary>The most characters of a name or a title, as the API documents it.</summary>
    private const int MaxNameLength = 100;

    /// <summary>The fewest characters of a title.</summary>
    private const int MinTitleLength = 2;

    /// <summary>The most characters of an e-mail address.</summary>
    private const int MaxEmailLength = 200;

    /// <summary>Builds the contact from the settings, or nothing when one is missing or does not fit the documented format.</summary>
    /// <param name="read">Reads a setting by its key in <see cref="GoGetSslConfigKeys"/>.</param>
    /// <returns>The contact, or <see langword="null"/>.</returns>
    public static GoGetSslContact? TryCreate(Func<string, string?> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        var contact = new GoGetSslContact(
            read(GoGetSslConfigKeys.ContactFirstName)?.Trim() ?? string.Empty,
            read(GoGetSslConfigKeys.ContactLastName)?.Trim() ?? string.Empty,
            read(GoGetSslConfigKeys.ContactTitle)?.Trim() ?? string.Empty,
            read(GoGetSslConfigKeys.ContactEmail)?.Trim() ?? string.Empty,
            read(GoGetSslConfigKeys.ContactPhone)?.Trim() ?? string.Empty,
            read(GoGetSslConfigKeys.ContactCity)?.Trim() ?? string.Empty,
            read(GoGetSslConfigKeys.ContactCountry)?.Trim() ?? string.Empty);
        return contact.IsValid() ? contact : null;
    }

    /// <summary>Tells whether every member fits the format the API documents.</summary>
    /// <returns><see langword="true"/> when the contact can be sent.</returns>
    private bool IsValid()
    {
        return FirstName.Length is > 0 and <= MaxNameLength
            && LastName.Length is > 0 and <= MaxNameLength
            && Title.Length is >= MinTitleLength and <= MaxNameLength
            && Email.Length is > 0 and <= MaxEmailLength
            && Email.Contains('@', StringComparison.Ordinal)
            && PhonePattern().IsMatch(Phone)
            && City.Length > 0
            && CountryPattern().IsMatch(CountryCode);
    }

    /// <summary>A phone number as the API documents it.</summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex(@"^\+?[0-9 .\-]{5,20}$", RegexOptions.CultureInvariant)]
    private static partial Regex PhonePattern();

    /// <summary>Two upper case ASCII letters.</summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex("^[A-Z]{2}$", RegexOptions.CultureInvariant)]
    private static partial Regex CountryPattern();
}
