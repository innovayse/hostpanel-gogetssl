using System.Text.Json;
using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure.Dtos;

/// <summary>
/// The error envelope of every GoGetSSL call: <c>{"error": true, "message": "...", "description": "..."}</c>. The
/// description is free text and is deliberately not mapped, so it can never be read, logged or returned.
/// </summary>
internal sealed record GoGetSslErrorWire
{
    /// <summary>Gets the error flag; <c>true</c> on an error answer.</summary>
    [JsonPropertyName("error")]
    public JsonElement Error { get; init; }

    /// <summary>Gets the message: a documented code (<c>"106"</c>) or a fixed sentence.</summary>
    [JsonPropertyName("message")]
    public JsonElement Message { get; init; }
}
