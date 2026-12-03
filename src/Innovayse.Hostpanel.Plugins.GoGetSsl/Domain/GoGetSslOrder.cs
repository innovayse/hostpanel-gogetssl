using Hostpanel.Sdk.Plugins.Certificates;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;

/// <summary>
/// One order as <c>getOrderStatus</c> answers it, reduced to what the plugin uses. The CSR is kept only as its
/// fingerprint, and the contact members of the answer are never read.
/// </summary>
/// <param name="OrderId">The GoGetSSL order id, digits only.</param>
/// <param name="StatusWord">The status word, read by <see cref="GoGetSslOrderStatuses"/>.</param>
/// <param name="CommonName">The primary domain of the order, lower case, or <see langword="null"/> when the answer has none.</param>
/// <param name="CsrFingerprint">The fingerprint of the order's CSR (<see cref="GoGetSslCsr"/>), or <see langword="null"/>.</param>
/// <param name="CertificatePem">The leaf certificate (<c>crt_code</c>), or <see langword="null"/> while there is none.</param>
/// <param name="ChainPem">The intermediate certificates (<c>ca_code</c>), or <see langword="null"/>.</param>
/// <param name="ValidationSteps">The validation steps of the primary domain and of each additional name.</param>
public sealed record GoGetSslOrder(
    string OrderId,
    string? StatusWord,
    string? CommonName,
    string? CsrFingerprint,
    string? CertificatePem,
    string? ChainPem,
    IReadOnlyList<CertificateValidationStep> ValidationSteps)
{
    /// <summary>Gets whether the answer carries a certificate.</summary>
    public bool HasCertificate => !string.IsNullOrWhiteSpace(CertificatePem);
}
