using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure.Dtos;

/// <summary>The answer of a login: <c>{"key": "..."}</c>.</summary>
internal sealed record GoGetSslAuthWire
{
    /// <summary>Gets the auth key; a secret, valid for 365 days by the documentation.</summary>
    [JsonPropertyName("key")]
    public string? Key { get; init; }

    /// <summary>Prints nothing of the key.</summary>
    /// <returns>The description.</returns>
    public override string ToString()
    {
        return "GoGetSslAuthWire { Key = *** }";
    }
}
