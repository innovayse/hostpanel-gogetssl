namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure.Configuration;

/// <summary>The labels of the calls, used in log lines and exception messages instead of an address.</summary>
internal static class GoGetSslOperations
{
    /// <summary>Login.</summary>
    public const string Login = "login";

    /// <summary>The product listing.</summary>
    public const string ListProducts = "list products";

    /// <summary>The account balance.</summary>
    public const string ReadBalance = "read balance";

    /// <summary>A new order.</summary>
    public const string AddOrder = "add order";

    /// <summary>A renewal order.</summary>
    public const string AddRenewOrder = "add renewal order";

    /// <summary>One order's status.</summary>
    public const string GetOrder = "get order status";

    /// <summary>The order listing.</summary>
    public const string ListOrders = "list orders";

    /// <summary>A reissue.</summary>
    public const string Reissue = "reissue order";

    /// <summary>A cancel request.</summary>
    public const string Cancel = "cancel order";
}
