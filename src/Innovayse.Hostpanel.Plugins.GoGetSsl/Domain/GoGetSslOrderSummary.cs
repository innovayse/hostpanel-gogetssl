namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;

/// <summary>One line of the order listing (<c>orders/ssl/all</c>): an order id and its status word.</summary>
/// <param name="OrderId">The order id, digits only.</param>
/// <param name="StatusWord">The status word.</param>
public sealed record GoGetSslOrderSummary(string OrderId, string? StatusWord);
