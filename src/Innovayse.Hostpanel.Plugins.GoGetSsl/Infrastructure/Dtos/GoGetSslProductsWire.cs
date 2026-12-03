using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure.Dtos;

/// <summary>The answer of <c>getSslProducts</c>: <c>{"products": [...], "success": true}</c>.</summary>
internal sealed record GoGetSslProductsWire
{
    /// <summary>Gets the products.</summary>
    [JsonPropertyName("products")]
    public IReadOnlyList<GoGetSslProductWire>? Products { get; init; }
}
