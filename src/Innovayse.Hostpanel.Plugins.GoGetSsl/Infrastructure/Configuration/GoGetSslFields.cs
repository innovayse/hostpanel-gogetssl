namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure.Configuration;

/// <summary>The query and form field names the plugin sends, exactly as the GoGetSSL API documentation names them.</summary>
internal static class GoGetSslFields
{
    /// <summary>The auth key of every call after login. A secret: it is never logged.</summary>
    public const string AuthKey = "auth_key";

    /// <summary>The reseller user name at login.</summary>
    public const string User = "user";

    /// <summary>The API password at login. A secret: it is never logged.</summary>
    public const string Pass = "pass";

    /// <summary>The page size of a listing.</summary>
    public const string Limit = "limit";

    /// <summary>The page offset of a listing.</summary>
    public const string Offset = "offset";

    /// <summary>The product id.</summary>
    public const string ProductId = "product_id";

    /// <summary>The validity period in months.</summary>
    public const string Period = "period";

    /// <summary>The certificate signing request.</summary>
    public const string Csr = "csr";

    /// <summary>The number of server licences; required.</summary>
    public const string ServerCount = "server_count";

    /// <summary>The validation word.</summary>
    public const string DcvMethod = "dcv_method";

    /// <summary>The approver address of the primary domain.</summary>
    public const string ApproverEmail = "approver_email";

    /// <summary>The approver addresses of the additional names, comma separated, in the order of <see cref="DnsNames"/>.</summary>
    public const string ApproverEmails = "approver_emails";

    /// <summary>The additional names, comma separated.</summary>
    public const string DnsNames = "dns_names";

    /// <summary>The order id of a cancel.</summary>
    public const string OrderId = "order_id";

    /// <summary>The reason of a cancel.</summary>
    public const string Reason = "reason";

    /// <summary>The prefix of the administrative contact fields.</summary>
    public const string AdminPrefix = "admin_";

    /// <summary>The prefix of the technical contact fields.</summary>
    public const string TechPrefix = "tech_";

    /// <summary>The first name of a contact, after its prefix.</summary>
    public const string FirstName = "firstname";

    /// <summary>The last name of a contact, after its prefix.</summary>
    public const string LastName = "lastname";

    /// <summary>The phone of a contact, after its prefix.</summary>
    public const string Phone = "phone";

    /// <summary>The title of a contact, after its prefix.</summary>
    public const string Title = "title";

    /// <summary>The e-mail address of a contact, after its prefix.</summary>
    public const string Email = "email";

    /// <summary>The city of a contact, after its prefix.</summary>
    public const string City = "city";

    /// <summary>The country of a contact, after its prefix.</summary>
    public const string Country = "country";

    /// <summary>The organization of a contact, after its prefix.</summary>
    public const string Organization = "organization";

    /// <summary>The first address line of a contact, after its prefix.</summary>
    public const string AddressLine = "addressline1";

    /// <summary>The organization name.</summary>
    public const string OrgName = "org_name";

    /// <summary>The organization address line.</summary>
    public const string OrgAddressLine = "org_addressline1";

    /// <summary>The organization city.</summary>
    public const string OrgCity = "org_city";

    /// <summary>The organization country.</summary>
    public const string OrgCountry = "org_country";

    /// <summary>The organization phone.</summary>
    public const string OrgPhone = "org_phone";

    /// <summary>The organization postal code.</summary>
    public const string OrgPostalCode = "org_postalcode";

    /// <summary>
    /// The organization division, which the vendor documents as required for OV and EV orders. It is the organization record,
    /// not the certificate subject: the Baseline Requirements forbid the OU attribute in public TLS certificates.
    /// </summary>
    public const string OrgDivision = "org_division";

    /// <summary>The organization region.</summary>
    public const string OrgRegion = "org_region";

    /// <summary>The one server licence every order asks for.</summary>
    public const string OneServer = "1";

    /// <summary>The separator of a list of names.</summary>
    public const string NameSeparator = ",";
}
