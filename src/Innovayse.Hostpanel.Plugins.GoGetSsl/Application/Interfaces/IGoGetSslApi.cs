using Hostpanel.Sdk.Plugins.Certificates;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Enums;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Application.Interfaces;

/// <summary>
/// The calls the plugin makes to the GoGetSSL reseller API for one reseller account. Each answers a value or a clear
/// refusal; an outcome that is unknown is thrown as a <see cref="GoGetSslApiException"/>. Logging in, and logging in again
/// when the auth key is no longer accepted, happens inside the implementation.
/// </summary>
internal interface IGoGetSslApi
{
    /// <summary>Lists the SSL products with their prices in the account currency.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The products, or a refusal.</returns>
    /// <exception cref="GoGetSslApiException">The outcome is unknown.</exception>
    Task<GoGetSslResult<IReadOnlyList<CertificateProduct>>> ListProductsAsync(CancellationToken ct);

    /// <summary>Places a new order, or a renewal.</summary>
    /// <param name="form">What to order.</param>
    /// <param name="renewal">Whether to place it as a renewal (<c>add_ssl_renew_order</c>).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The new order id, or a refusal, which means no order was placed.</returns>
    /// <exception cref="GoGetSslApiException">The outcome is unknown: the order may or may not exist.</exception>
    Task<GoGetSslResult<string>> PlaceOrderAsync(GoGetSslOrderForm form, bool renewal, CancellationToken ct);

    /// <summary>Reads one order.</summary>
    /// <param name="orderId">The order id, valid.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order, or a refusal (<see cref="GoGetSslFailure.NotFound"/> for an order the account does not hold).</returns>
    /// <exception cref="GoGetSslApiException">The outcome is unknown.</exception>
    Task<GoGetSslResult<GoGetSslOrder>> GetOrderAsync(string orderId, CancellationToken ct);

    /// <summary>Lists the newest orders of the account.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The first page of the listing, or a refusal.</returns>
    /// <exception cref="GoGetSslApiException">The outcome is unknown.</exception>
    Task<GoGetSslResult<GoGetSslOrderPage>> ListRecentOrdersAsync(CancellationToken ct);

    /// <summary>Reissues the certificate of an order with a new CSR.</summary>
    /// <param name="form">The order, the CSR, the names and the validation.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order id GoGetSSL answered, or a refusal.</returns>
    /// <exception cref="GoGetSslApiException">The outcome is unknown.</exception>
    Task<GoGetSslResult<string>> ReissueAsync(GoGetSslReissueForm form, CancellationToken ct);

    /// <summary>Asks GoGetSSL to cancel an order, which it reviews within 2 to 48 hours.</summary>
    /// <param name="orderId">The order id, valid.</param>
    /// <param name="reason">The reason for GoGetSSL's records.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="null"/> when the request was accepted, otherwise the refusal.</returns>
    /// <exception cref="GoGetSslApiException">The outcome is unknown.</exception>
    Task<GoGetSslFailure?> RequestCancelAsync(string orderId, string reason, CancellationToken ct);

    /// <summary>Logs in and reads the account balance, which proves the credentials and the address.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="null"/> when the account answered, otherwise the refusal.</returns>
    /// <exception cref="GoGetSslApiException">The outcome is unknown.</exception>
    Task<GoGetSslFailure?> TestAsync(CancellationToken ct);
}
