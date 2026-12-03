using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Application;

/// <summary>
/// The checks of an order, a renewal or a reissue that GoGetSSL documents and the plugin can make before it sends
/// anything, so a request GoGetSSL would refuse is refused without a call.
/// </summary>
internal static class GoGetSslOrderRules
{
    /// <summary>The prefix of a wildcard name.</summary>
    private const string WildcardPrefix = "*.";

    /// <summary>The most digits of a product id the plugin sends.</summary>
    private const int MaxProductIdLength = 10;

    /// <summary>Checks the product and the term of an order.</summary>
    /// <param name="productId">The product id; GoGetSSL ids are digits.</param>
    /// <param name="termMonths">The term in months.</param>
    /// <returns>The refusal, or <see langword="null"/> when they can be sent.</returns>
    public static PanelRefusalReason? CheckProduct(string productId, int termMonths)
    {
        var isId = productId is { Length: > 0 and <= MaxProductIdLength } && productId.All(char.IsAsciiDigit);
        return isId && termMonths > 0 ? null : PanelRefusalReason.ProductUnknown;
    }

    /// <summary>
    /// Checks the validation against the names. E-mail validation needs an approver address for the common name and for
    /// every additional name, because GoGetSSL takes one per name; file validation is not allowed for a wildcard name; and a
    /// TXT record is refused, because GoGetSSL's <c>dns</c> method is a CNAME record and the API documents no TXT method.
    /// </summary>
    /// <param name="commonName">The common name.</param>
    /// <param name="sans">The additional names.</param>
    /// <param name="dcv">The validation the client chose.</param>
    /// <returns>The refusal, or <see langword="null"/> when the validation can be sent.</returns>
    public static PanelRefusalReason? CheckValidation(string commonName, IReadOnlyList<string> sans, CertificateDcvChoice dcv)
    {
        switch (dcv.Method)
        {
            case CertificateDcvMethod.Email:
                return string.IsNullOrWhiteSpace(dcv.ApproverEmailFor(commonName)) || sans.Any(name => string.IsNullOrWhiteSpace(dcv.ApproverEmailFor(name)))
                    ? PanelRefusalReason.DcvMethodNotAllowed
                    : null;
            case CertificateDcvMethod.Http:
                return IsWildcard(commonName) || sans.Any(IsWildcard) ? PanelRefusalReason.DcvMethodNotAllowed : null;
            case CertificateDcvMethod.Cname:
                return null;
            case CertificateDcvMethod.DnsTxt:
            default:
                return PanelRefusalReason.DcvMethodNotAllowed;
        }
    }

    /// <summary>The approver address of the common name, for e-mail validation only.</summary>
    /// <param name="commonName">The common name.</param>
    /// <param name="dcv">The validation the client chose, already checked by <see cref="CheckValidation"/>.</param>
    /// <returns>The address, or <see langword="null"/> for any other method.</returns>
    public static string? PrimaryApprover(string commonName, CertificateDcvChoice dcv)
    {
        return dcv.Method == CertificateDcvMethod.Email ? dcv.ApproverEmailFor(commonName) : null;
    }

    /// <summary>The approver addresses of the additional names, in their order, for e-mail validation only.</summary>
    /// <param name="sans">The additional names.</param>
    /// <param name="dcv">The validation the client chose, already checked by <see cref="CheckValidation"/>.</param>
    /// <returns>One address per additional name, or an empty list for any other method.</returns>
    /// <exception cref="InvalidOperationException">An additional name has no approver, so the validation was not checked.</exception>
    public static IReadOnlyList<string> AdditionalApprovers(IReadOnlyList<string> sans, CertificateDcvChoice dcv)
    {
        return dcv.Method == CertificateDcvMethod.Email
            ? sans.Select(name => dcv.ApproverEmailFor(name) ?? throw new InvalidOperationException("The validation was not checked.")).ToArray()
            : [];
    }

    /// <summary>Tells whether a name is a wildcard name.</summary>
    /// <param name="name">The name.</param>
    /// <returns><see langword="true"/> for a name that starts with <c>*.</c>.</returns>
    private static bool IsWildcard(string name)
    {
        return name.StartsWith(WildcardPrefix, StringComparison.Ordinal);
    }
}
