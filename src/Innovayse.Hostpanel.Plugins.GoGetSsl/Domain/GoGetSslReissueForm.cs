using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;

/// <summary>What a reissue sends to GoGetSSL (<c>orders/ssl/reissue/{order_id}</c>). The CSR and the approver address print masked.</summary>
/// <param name="OrderId">The order to reissue.</param>
/// <param name="CsrPem">The new certificate signing request. Printed masked.</param>
/// <param name="DcvMethod">The validation word of <see cref="GoGetSslDcvMethods"/>.</param>
/// <param name="ApproverEmail">The approver address of the common name for e-mail validation, otherwise <see langword="null"/>. Printed masked.</param>
/// <param name="AdditionalNames">The names besides the common name, lower case; empty for none.</param>
/// <param name="AdditionalApproverEmails">
/// The approver address of each additional name, in the order of <paramref name="AdditionalNames"/>, for e-mail validation;
/// empty for any other method. Printed masked.
/// </param>
public sealed partial record GoGetSslReissueForm(
    string OrderId,
    [property: SecretMember] string CsrPem,
    string DcvMethod,
    [property: SecretMember] string? ApproverEmail,
    IReadOnlyList<string> AdditionalNames,
    [property: SecretMember] IReadOnlyList<string> AdditionalApproverEmails);
