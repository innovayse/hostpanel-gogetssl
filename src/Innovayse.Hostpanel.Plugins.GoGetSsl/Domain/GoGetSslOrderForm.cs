using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;

/// <summary>
/// What a new order or a renewal sends to GoGetSSL (<c>add_ssl_order</c>, <c>add_ssl_renew_order</c>). The CSR and the
/// approver address print masked; the form holds no private key because the contract has none.
/// </summary>
/// <param name="ProductId">The GoGetSSL product id, digits only.</param>
/// <param name="PeriodMonths">The validity period in months.</param>
/// <param name="CsrPem">The certificate signing request. Printed masked.</param>
/// <param name="DcvMethod">The validation word of <see cref="GoGetSslDcvMethods"/>.</param>
/// <param name="ApproverEmail">The approver address of the common name for e-mail validation, otherwise <see langword="null"/>. Printed masked.</param>
/// <param name="AdditionalNames">The names besides the common name, lower case; empty for none.</param>
/// <param name="AdditionalApproverEmails">
/// The approver address of each additional name, in the order of <paramref name="AdditionalNames"/>, for e-mail validation;
/// empty for any other method. Printed masked.
/// </param>
/// <param name="Contact">The reseller's administrative and technical contact.</param>
/// <param name="Organization">
/// The organization of an organization or extended validation order, otherwise <see langword="null"/>. Its contact person's
/// name, read by <see cref="GoGetSslContactNames"/>, is sent on the administrative and technical contacts, and its division
/// as the organization unit.
/// </param>
public sealed partial record GoGetSslOrderForm(
    string ProductId,
    int PeriodMonths,
    [property: SecretMember] string CsrPem,
    string DcvMethod,
    [property: SecretMember] string? ApproverEmail,
    IReadOnlyList<string> AdditionalNames,
    [property: SecretMember] IReadOnlyList<string> AdditionalApproverEmails,
    GoGetSslContact Contact,
    CertificateOrganizationContact? Organization);
