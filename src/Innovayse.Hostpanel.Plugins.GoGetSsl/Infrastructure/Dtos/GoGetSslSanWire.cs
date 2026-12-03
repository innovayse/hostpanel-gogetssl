using System.Text.Json;
using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure.Dtos;

/// <summary>One additional name of an order and its validation, as <c>getOrderStatus</c> lists it under <c>san</c>.</summary>
internal sealed record GoGetSslSanWire
{
    /// <summary>Gets the name.</summary>
    [JsonPropertyName("san_name")]
    public string? SanName { get; init; }

    /// <summary>Gets the validation word.</summary>
    [JsonPropertyName("validation_method")]
    public string? ValidationMethod { get; init; }

    /// <summary>Gets the validation state: 0 not set, 1 processing, 2 validated; a number or text.</summary>
    [JsonPropertyName("status")]
    public JsonElement Status { get; init; }

    /// <summary>Gets the validation instructions, keyed by the validation word.</summary>
    [JsonPropertyName("validation")]
    public JsonElement Validation { get; init; }
}
