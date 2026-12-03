using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure.Dtos;

/// <summary>The answer of <c>getAllSSLOrders</c>: <c>{"orders": [...], "limit": ..., "offset": ..., "count": ..., "success": true}</c>.</summary>
internal sealed record GoGetSslOrderListWire
{
    /// <summary>Gets the orders of the page.</summary>
    [JsonPropertyName("orders")]
    public IReadOnlyList<GoGetSslOrderListItemWire>? Orders { get; init; }
}
