using System.Text.Json;
using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure.Dtos;

/// <summary>One product of <c>getSslProducts</c>, with the members the plugin reads.</summary>
internal sealed record GoGetSslProductWire
{
    /// <summary>Gets the product id, written as text.</summary>
    [JsonPropertyName("id")]
    public JsonElement Id { get; init; }

    /// <summary>Gets the product name.</summary>
    [JsonPropertyName("product")]
    public string? Product { get; init; }

    /// <summary>Gets the validation type word, for example <c>domain_validation</c>.</summary>
    [JsonPropertyName("product_type")]
    public string? ProductType { get; init; }

    /// <summary>Gets whether the product takes additional names (1/0).</summary>
    [JsonPropertyName("san_enabled")]
    public JsonElement SanEnabled { get; init; }

    /// <summary>Gets whether the common name may be a wildcard (1/0).</summary>
    [JsonPropertyName("wildcard_enabled")]
    public JsonElement WildcardEnabled { get; init; }

    /// <summary>Gets the most additional names, for a product that takes them.</summary>
    [JsonPropertyName("san_max")]
    public JsonElement SanMax { get; init; }

    /// <summary>Gets the prices: one member per period in months, plus <c>vendor</c>, <c>san</c> and <c>wildcard_san</c> objects.</summary>
    [JsonPropertyName("prices")]
    public JsonElement Prices { get; init; }
}
