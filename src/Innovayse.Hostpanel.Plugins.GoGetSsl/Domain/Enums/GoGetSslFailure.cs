namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Enums;

/// <summary>
/// A clear refusal GoGetSSL answered with its error envelope (<c>"error": true</c>), classified from the documented
/// <c>message</c> value only. The values start at 1 and are never renumbered.
/// </summary>
public enum GoGetSslFailure
{
    /// <summary>The auth key is missing or no longer accepted; the plugin logs in again once and repeats the call.</summary>
    AuthenticationRequired = 1,

    /// <summary>The reseller user name or API password was refused at login.</summary>
    AuthenticationFailed = 2,

    /// <summary>The order does not exist for this reseller account.</summary>
    NotFound = 3,

    /// <summary>The product id, or its validity period, is not one GoGetSSL sells.</summary>
    ProductUnknown = 4,

    /// <summary>The certificate signing request was refused.</summary>
    CsrInvalid = 5,

    /// <summary>The order cannot be reissued in its current state.</summary>
    NotReissuable = 6,

    /// <summary>Any other refusal; the vendor's text is never read beyond its documented code.</summary>
    Other = 7,
}
