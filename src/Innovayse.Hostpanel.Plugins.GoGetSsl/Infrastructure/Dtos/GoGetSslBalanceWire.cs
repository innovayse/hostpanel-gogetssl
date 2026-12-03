using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure.Dtos;

/// <summary>The answer of <c>getAccountBalance</c>; only the currency is read, the currency every price of the account is in.</summary>
internal sealed record GoGetSslBalanceWire
{
    /// <summary>Gets the account currency, for example <c>EUR</c>.</summary>
    [JsonPropertyName("currency")]
    public string? Currency { get; init; }
}
