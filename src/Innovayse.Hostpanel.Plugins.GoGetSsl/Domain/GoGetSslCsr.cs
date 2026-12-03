using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;

/// <summary>
/// The fingerprint of a certificate signing request: the SHA-256 of its base64 body, without the PEM header, footer and
/// line breaks. It identifies the CSR, and so the key pair of the order, without keeping the CSR itself: the plugin
/// store holds only the fingerprint, and an order GoGetSSL holds is matched to a lost answer by it.
/// </summary>
public static class GoGetSslCsr
{
    /// <summary>The marker that starts every PEM header and footer line.</summary>
    private const string PemBoundary = "-----";

    /// <summary>Computes the fingerprint of a CSR in PEM form.</summary>
    /// <param name="pem">The CSR, with any line endings.</param>
    /// <returns>The fingerprint in lower case hexadecimal, or <see langword="null"/> when the text has no body.</returns>
    public static string? Fingerprint(string? pem)
    {
        if (string.IsNullOrWhiteSpace(pem))
        {
            return null;
        }

        var body = new StringBuilder(pem.Length);
        foreach (var line in pem.Split('\n'))
        {
            var trimmed = line.Trim();
            if (trimmed.StartsWith(PemBoundary, StringComparison.Ordinal))
            {
                continue;
            }

            foreach (var character in trimmed)
            {
                if (!char.IsWhiteSpace(character))
                {
                    body.Append(character);
                }
            }
        }

        if (body.Length == 0)
        {
            return null;
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(body.ToString()))).ToLowerInvariant();
    }
}
