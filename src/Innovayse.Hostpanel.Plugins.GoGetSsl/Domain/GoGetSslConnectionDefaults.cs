namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;

/// <summary>Where the GoGetSSL reseller API answers, as its documentation states (<c>https://my.gogetssl.com/api/</c>).</summary>
public static class GoGetSslConnectionDefaults
{
    /// <summary>The one host name of the API.</summary>
    public const string Host = "my.gogetssl.com";

    /// <summary>The HTTPS port.</summary>
    public const int Port = 443;

    /// <summary>The path every call starts with, with its trailing slash.</summary>
    public const string BasePath = "/api/";
}
