using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure;

/// <summary>
/// How the plugin reads the API's JSON. The options are the plain defaults: member names match exactly, as the Wire records
/// pin them with <c>JsonPropertyName</c>. The members GoGetSSL writes sometimes as a number and sometimes as text are read
/// as a <see cref="JsonElement"/> and converted by <see cref="GoGetSslWireValues"/>.
/// </summary>
internal static class GoGetSslJson
{
    /// <summary>The options every read uses.</summary>
    public static readonly JsonSerializerOptions Options = new();
}
