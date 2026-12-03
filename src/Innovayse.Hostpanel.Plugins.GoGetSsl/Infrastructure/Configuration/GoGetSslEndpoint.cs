using System.Security.Cryptography;
using System.Text;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure.Configuration;

/// <summary>
/// Where the GoGetSSL API answers and the reseller credentials the plugin logs in with. The API has one address,
/// <c>https://my.gogetssl.com/api/</c>, and the plugin sends credentials and auth keys nowhere else: a server record that
/// names another host or port, or is not saved with SSL, gets no endpoint. The user name is the server's
/// <see cref="PanelServerConnection.Username"/> and the API password its <see cref="PanelServerConnection.Password"/>,
/// both kept encrypted by the host. Neither appears in <see cref="ToString"/>.
/// </summary>
internal sealed class GoGetSslEndpoint
{
    /// <summary>The separator between two query arguments.</summary>
    private const string ArgumentSeparator = "&";

    /// <summary>The separator between the name and the value of a query argument.</summary>
    private const string ValueSeparator = "=";

    /// <summary>The address of the API root: the one host, HTTPS, the standard port.</summary>
    private static readonly Uri ApiAddress =
        new UriBuilder(Uri.UriSchemeHttps, GoGetSslConnectionDefaults.Host, GoGetSslConnectionDefaults.Port).Uri;

    /// <summary>The reseller user name.</summary>
    private readonly string _user;

    /// <summary>The API password, kept private so only the login form can read it.</summary>
    private readonly string _password;

    /// <summary>Initializes the endpoint.</summary>
    /// <param name="user">The reseller user name.</param>
    /// <param name="password">The API password.</param>
    private GoGetSslEndpoint(string user, string password)
    {
        _user = user;
        _password = password;
        CredentialId = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(user + "\n" + password)));
    }

    /// <summary>Gets the address of the API host.</summary>
    public Uri BaseAddress => ApiAddress;

    /// <summary>
    /// Gets a one-way identifier of the credentials, which keys the cached auth key: a changed password logs in again, and
    /// the cache never holds the credentials themselves.
    /// </summary>
    public string CredentialId { get; }

    /// <summary>Builds the endpoint of a server the host saved.</summary>
    /// <param name="server">The server: host name, optional port, SSL setting, user name and API password.</param>
    /// <returns>
    /// The endpoint, or <see langword="null"/> when a credential is missing or holds a control character, the server is not
    /// saved with SSL, or the host name or the port is not the API's.
    /// </returns>
    public static GoGetSslEndpoint? TryCreate(PanelServerConnection server)
    {
        ArgumentNullException.ThrowIfNull(server);
        if (!server.UseSsl
            || string.IsNullOrWhiteSpace(server.Username)
            || string.IsNullOrEmpty(server.Password)
            || server.Username.Any(char.IsControl)
            || server.Password.Any(char.IsControl))
        {
            return null;
        }

        var isApiHost = string.Equals(server.Hostname?.Trim(), GoGetSslConnectionDefaults.Host, StringComparison.OrdinalIgnoreCase);
        var isApiPort = server.Port is null || server.Port == GoGetSslConnectionDefaults.Port;
        return isApiHost && isApiPort ? new GoGetSslEndpoint(server.Username.Trim(), server.Password) : null;
    }

    /// <summary>Builds the address of a call.</summary>
    /// <param name="path">The path below <c>/api/</c>.</param>
    /// <param name="query">The query arguments in clear text; the auth key among them when the call needs one.</param>
    /// <returns>The absolute address with the arguments escaped.</returns>
    public Uri Resolve(string path, IEnumerable<KeyValuePair<string, string>> query)
    {
        var text = string.Join(
            ArgumentSeparator,
            query.Select(pair => Uri.EscapeDataString(pair.Key) + ValueSeparator + Uri.EscapeDataString(pair.Value)));
        return new UriBuilder(BaseAddress) { Path = GoGetSslConnectionDefaults.BasePath + path, Query = text }.Uri;
    }

    /// <summary>Builds the form of the login call.</summary>
    /// <returns>The user name and the API password; the password is a secret.</returns>
    public IReadOnlyList<KeyValuePair<string, string>> LoginForm()
    {
        return
        [
            new KeyValuePair<string, string>(GoGetSslFields.User, _user),
            new KeyValuePair<string, string>(GoGetSslFields.Pass, _password),
        ];
    }

    /// <summary>Describes the endpoint without its credentials.</summary>
    /// <returns>The description.</returns>
    public override string ToString()
    {
        return $"GoGetSslEndpoint {{ BaseAddress = {BaseAddress}, User = ***, Password = *** }}";
    }
}
