using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Tests.Support;

/// <summary>
/// Synthetic certificate material made in memory for the tests: a CSR, a leaf certificate and an intermediate. The keys
/// are thrown away; nothing here is a real certificate, and no private key ever reaches the plugin.
/// </summary>
internal static class TestCertificates
{
    /// <summary>The start of validity of the sample leaf, the documented <c>valid_from</c>.</summary>
    public static readonly DateTimeOffset NotBefore = new(2026, 4, 13, 0, 0, 0, TimeSpan.Zero);

    /// <summary>The end of validity of the sample leaf, the documented <c>valid_till</c>.</summary>
    public static readonly DateTimeOffset NotAfter = new(2026, 10, 28, 23, 59, 59, TimeSpan.Zero);

    /// <summary>Creates a CSR in PEM form for a common name.</summary>
    /// <param name="commonName">The common name.</param>
    /// <returns>The CSR; its key is thrown away.</returns>
    public static string Csr(string commonName = "example.test")
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=" + commonName, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return request.CreateSigningRequestPem();
    }

    /// <summary>Creates a self-signed leaf certificate valid from <see cref="NotBefore"/> to <see cref="NotAfter"/>.</summary>
    /// <param name="serialNumber">The serial number of the certificate, upper case hexadecimal.</param>
    /// <returns>The certificate in PEM form.</returns>
    public static string Leaf(out string serialNumber)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=example.test", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(NotBefore, NotAfter);
        serialNumber = certificate.SerialNumber.ToUpperInvariant();
        return certificate.ExportCertificatePem();
    }

    /// <summary>Creates a self-signed certificate that stands for the intermediate of the chain.</summary>
    /// <returns>The certificate in PEM form.</returns>
    public static string Intermediate()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=Sample Intermediate CA", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(NotBefore.AddYears(-1), NotAfter.AddYears(1));
        return certificate.ExportCertificatePem();
    }
}
