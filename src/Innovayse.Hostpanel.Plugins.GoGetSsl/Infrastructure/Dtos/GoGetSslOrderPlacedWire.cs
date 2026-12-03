using System.Text.Json;
using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure.Dtos;

/// <summary>The answer of <c>addSSLOrder</c>, <c>addSSLRenewOrder</c> and <c>reissueSSLOrder</c>; only the order id is read.</summary>
internal sealed record GoGetSslOrderPlacedWire
{
    /// <summary>Gets the order id, written as a number or as text.</summary>
    [JsonPropertyName("order_id")]
    public JsonElement OrderId { get; init; }
}
