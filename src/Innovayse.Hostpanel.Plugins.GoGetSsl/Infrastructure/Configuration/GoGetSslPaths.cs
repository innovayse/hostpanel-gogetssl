namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure.Configuration;

/// <summary>The paths of the calls below <c>/api/</c>, exactly as the GoGetSSL API documentation writes them.</summary>
internal static class GoGetSslPaths
{
    /// <summary>Login: exchanges the user name and API password for an auth key.</summary>
    public const string Auth = "auth";

    /// <summary>The SSL products with their prices (<c>getSslProducts</c>).</summary>
    public const string SslProducts = "products/ssl";

    /// <summary>The account balance and its currency (<c>getAccountBalance</c>).</summary>
    public const string Balance = "account/balance";

    /// <summary>A new order (<c>addSSLOrder</c>).</summary>
    public const string AddOrder = "orders/add_ssl_order";

    /// <summary>A renewal order (<c>addSSLRenewOrder</c>).</summary>
    public const string AddRenewOrder = "orders/add_ssl_renew_order";

    /// <summary>The listing of every SSL order (<c>getAllSSLOrders</c>).</summary>
    public const string AllOrders = "orders/ssl/all";

    /// <summary>A cancel request (<c>cancelOrder</c>), with the trailing slash the documentation writes.</summary>
    public const string Cancel = "orders/cancel_ssl_order/";

    /// <summary>Builds the path of one order's status (<c>getOrderStatus</c>).</summary>
    /// <param name="orderId">The order id, valid.</param>
    /// <returns>The path.</returns>
    public static string Status(string orderId) => "orders/status/" + orderId;

    /// <summary>Builds the path of one order's reissue (<c>reissueSSLOrder</c>).</summary>
    /// <param name="orderId">The order id, valid.</param>
    /// <returns>The path.</returns>
    public static string Reissue(string orderId) => "orders/ssl/reissue/" + orderId;
}
