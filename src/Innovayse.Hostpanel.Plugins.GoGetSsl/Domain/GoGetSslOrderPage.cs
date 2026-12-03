namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;

/// <summary>The newest orders of the account, as the first page of the order listing answers them.</summary>
/// <param name="Orders">The orders, newest first.</param>
/// <param name="HoldsEveryOrder">
/// Whether the page holds every order of the account (it is shorter than the page size), so an order missing from it
/// was never placed.
/// </param>
public sealed record GoGetSslOrderPage(IReadOnlyList<GoGetSslOrderSummary> Orders, bool HoldsEveryOrder);
