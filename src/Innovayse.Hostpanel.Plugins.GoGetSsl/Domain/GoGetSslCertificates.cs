using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Hostpanel.Sdk.Plugins.Certificates;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Enums;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;

/// <summary>
/// Turns the certificate files of an active order into the host's <see cref="IssuedCertificate"/>. The serial number and
/// the validity are read from the certificate itself, not from the dates GoGetSSL prints beside it. A text that holds a
/// private key, or a leaf that is not exactly one certificate, is never passed on.
/// </summary>
public static class GoGetSslCertificates
{
    /// <summary>The header of a PEM certificate block.</summary>
    private const string CertificateHeader = "-----BEGIN CERTIFICATE-----";

    /// <summary>The words every PEM private key header holds, whatever the key type.</summary>
    private const string PrivateKeyMarker = "PRIVATE KEY";

    /// <summary>Builds the issued certificate.</summary>
    /// <param name="certificatePem">The leaf certificate as GoGetSSL answered it.</param>
    /// <param name="chainPem">The intermediate certificates, or <see langword="null"/>.</param>
    /// <returns>The certificate, with its text normalized to line feeds.</returns>
    /// <exception cref="GoGetSslApiException">The text holds a private key, or the leaf is not one readable certificate.</exception>
    public static IssuedCertificate Read(string certificatePem, string? chainPem)
    {
        var leaf = Normalize(certificatePem);
        var chain = Normalize(chainPem ?? string.Empty);
        if (leaf.Contains(PrivateKeyMarker, StringComparison.OrdinalIgnoreCase)
            || chain.Contains(PrivateKeyMarker, StringComparison.OrdinalIgnoreCase))
        {
            throw new GoGetSslApiException(GoGetSslApiFailureKind.Unexpected, "the certificate answer holds a private key");
        }

        if (CountBlocks(leaf) != 1)
        {
            throw new GoGetSslApiException(GoGetSslApiFailureKind.Unexpected, "the certificate answer is not one certificate");
        }

        try
        {
            using var certificate = X509Certificate2.CreateFromPem(leaf);
            return new IssuedCertificate(
                leaf,
                chain,
                certificate.SerialNumber.ToUpperInvariant(),
                new DateTimeOffset(certificate.NotBefore.ToUniversalTime(), TimeSpan.Zero),
                new DateTimeOffset(certificate.NotAfter.ToUniversalTime(), TimeSpan.Zero));
        }
        catch (CryptographicException)
        {
            throw new GoGetSslApiException(GoGetSslApiFailureKind.Unexpected, "the certificate answer cannot be read");
        }
    }

    /// <summary>Reads the end of validity of a certificate, for the order state.</summary>
    /// <param name="certificatePem">The leaf certificate.</param>
    /// <returns>The end of validity, or <see langword="null"/> when the text is not one readable certificate.</returns>
    public static DateTimeOffset? TryReadNotAfter(string certificatePem)
    {
        var leaf = Normalize(certificatePem);
        if (CountBlocks(leaf) != 1)
        {
            return null;
        }

        try
        {
            using var certificate = X509Certificate2.CreateFromPem(leaf);
            return new DateTimeOffset(certificate.NotAfter.ToUniversalTime(), TimeSpan.Zero);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    /// <summary>Turns every line ending into a line feed and trims the text.</summary>
    /// <param name="pem">The text.</param>
    /// <returns>The normalized text.</returns>
    private static string Normalize(string pem)
    {
        return pem.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Trim();
    }

    /// <summary>Counts the certificate blocks in a text.</summary>
    /// <param name="pem">The text.</param>
    /// <returns>The number of certificate headers.</returns>
    private static int CountBlocks(string pem)
    {
        var count = 0;
        var index = pem.IndexOf(CertificateHeader, StringComparison.Ordinal);
        while (index >= 0)
        {
            count++;
            index = pem.IndexOf(CertificateHeader, index + CertificateHeader.Length, StringComparison.Ordinal);
        }

        return count;
    }
}
