using System.Text.Json;
using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure.Dtos;

/// <summary>One order of <c>getAllSSLOrders</c>.</summary>
internal sealed record GoGetSslOrderListItemWire
{
    /// <summary>Gets the order id, written as text.</summary>
    [JsonPropertyName("order_id")]
    public JsonElement OrderId { get; init; }

    /// <summary>Gets the status word.</summary>
    [JsonPropertyName("status")]
    public string? Status { get; init; }
}
