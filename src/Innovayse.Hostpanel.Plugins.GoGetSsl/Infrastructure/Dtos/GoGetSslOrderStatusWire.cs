using System.Text.Json;
using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure.Dtos;

/// <summary>
/// The answer of <c>getOrderStatus</c>, with the members the plugin reads. The contact and organization members of the
/// answer are deliberately not mapped: they are personal data the plugin has no use for.
/// </summary>
internal sealed record GoGetSslOrderStatusWire
{
    /// <summary>Gets the order id, written as a number or as text.</summary>
    [JsonPropertyName("order_id")]
    public JsonElement OrderId { get; init; }

    /// <summary>Gets the status word.</summary>
    [JsonPropertyName("status")]
    public string? Status { get; init; }

    /// <summary>Gets the primary domain, from the CSR.</summary>
    [JsonPropertyName("domain")]
    public string? Domain { get; init; }

    /// <summary>Gets the validation state of the primary domain: 0 or 1 not validated, 2 validated.</summary>
    [JsonPropertyName("dcv_status")]
    public JsonElement DcvStatus { get; init; }

    /// <summary>Gets the validation word of the primary domain.</summary>
    [JsonPropertyName("dcv_method")]
    public string? DcvMethod { get; init; }

    /// <summary>Gets the validation instructions of the primary domain, keyed by the validation word.</summary>
    [JsonPropertyName("approver_method")]
    public JsonElement ApproverMethod { get; init; }

    /// <summary>Gets the CSR of the order; only its fingerprint is kept.</summary>
    [JsonPropertyName("csr_code")]
    public string? CsrCode { get; init; }

    /// <summary>Gets the leaf certificate of an active order.</summary>
    [JsonPropertyName("crt_code")]
    public string? CrtCode { get; init; }

    /// <summary>Gets the intermediate certificates of an active order.</summary>
    [JsonPropertyName("ca_code")]
    public string? CaCode { get; init; }

    /// <summary>Gets the additional names with their validation.</summary>
    [JsonPropertyName("san")]
    public IReadOnlyList<GoGetSslSanWire>? San { get; init; }

    /// <summary>Prints the order id and status only: the other members hold a CSR and certificates.</summary>
    /// <returns>The description.</returns>
    public override string ToString()
    {
        return $"GoGetSslOrderStatusWire {{ OrderId = {OrderId}, Status = {Status} }}";
    }
}
