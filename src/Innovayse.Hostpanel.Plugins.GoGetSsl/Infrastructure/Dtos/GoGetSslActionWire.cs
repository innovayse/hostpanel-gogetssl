using System.Text.Json;
using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure.Dtos;

/// <summary>The answer of a call that only confirms, such as <c>cancelOrder</c>: <c>{"message": "...", "success": true}</c>. The message is not mapped.</summary>
internal sealed record GoGetSslActionWire
{
    /// <summary>Gets the success flag.</summary>
    [JsonPropertyName("success")]
    public JsonElement Success { get; init; }
}
