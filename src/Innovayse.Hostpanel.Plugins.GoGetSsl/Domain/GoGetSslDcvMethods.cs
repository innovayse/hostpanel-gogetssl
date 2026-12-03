using Hostpanel.Sdk.Plugins.Enums;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;

/// <summary>
/// The domain control validation words of GoGetSSL (<c>email</c>, <c>http</c>, <c>https</c>, <c>dns</c>) and the host's methods.
/// GoGetSSL's <c>dns</c> is a CNAME record; the API documents no TXT record method, so <see cref="CertificateDcvMethod.DnsTxt"/>
/// has no word and is refused before anything is sent.
/// </summary>
public static class GoGetSslDcvMethods
{
    /// <summary>Approval e-mail.</summary>
    public const string Email = "email";

    /// <summary>A file served over HTTP.</summary>
    public const string Http = "http";

    /// <summary>A file served over HTTPS.</summary>
    public const string Https = "https";

    /// <summary>A CNAME record.</summary>
    public const string Dns = "dns";

    /// <summary>The word sent for a method the client chose.</summary>
    /// <param name="method">The host's method.</param>
    /// <returns>The GoGetSSL word.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The method has no GoGetSSL word, such as <see cref="CertificateDcvMethod.DnsTxt"/>.</exception>
    public static string ToWire(CertificateDcvMethod method)
    {
        return method switch
        {
            CertificateDcvMethod.Email => Email,
            CertificateDcvMethod.Http => Http,
            CertificateDcvMethod.Cname => Dns,
            _ => throw new ArgumentOutOfRangeException(nameof(method), method, "Unknown validation method."),
        };
    }

    /// <summary>Reads a word GoGetSSL answered.</summary>
    /// <param name="word">The word.</param>
    /// <returns>The host's method, or <see langword="null"/> for a word the documentation does not list.</returns>
    public static CertificateDcvMethod? FromWire(string? word)
    {
        return word switch
        {
            Email => CertificateDcvMethod.Email,
            Http or Https => CertificateDcvMethod.Http,
            Dns => CertificateDcvMethod.Cname,
            _ => null,
        };
    }
}
