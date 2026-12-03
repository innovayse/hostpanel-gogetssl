using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;

/// <summary>
/// Classifies the error envelope GoGetSSL answers (<c>{"error": true, "message": ..., "description": ...}</c>) from its
/// <c>message</c> member alone. GoGetSSL has no other structured code: <c>message</c> is either a number or a fixed
/// sentence, and both are matched exactly against the values the API documentation shows. The <c>description</c> is free
/// text that can repeat caller values, so it is never read.
/// </summary>
public static class GoGetSslErrors
{
    /// <summary>The documented message of a call without a valid auth key.</summary>
    public const string AuthKeyRequired = "Auth key required for this method";

    /// <summary>The documented message of a refused login.</summary>
    public const string WrongCredentials = "Wrong username/password";

    /// <summary>The documented message of a cancel for an order the account does not hold.</summary>
    public const string OrderNotFound = "Order not found.";

    /// <summary>The documented code of an order id that is not the account's (<c>Invalid order ID ... for customer ...</c>).</summary>
    public const string InvalidOrderCode = "120";

    /// <summary>The documented message of a product id that is not sold.</summary>
    public const string ProductIdRequired = "Valid product ID is required";

    /// <summary>The documented code of a validity period the product is not sold for.</summary>
    public const string PeriodUnsupportedCode = "106";

    /// <summary>The documented message of a refused CSR.</summary>
    public const string CsrInvalid = "CSR is invalid";

    /// <summary>The documented code of an order that cannot be reissued now.</summary>
    public const string NotReissuableCode = "122";

    /// <summary>Classifies the <c>message</c> of an error envelope.</summary>
    /// <param name="message">The message member as text, or <see langword="null"/> when the envelope has none.</param>
    /// <returns>The failure; <see cref="GoGetSslFailure.Other"/> for every value the documentation does not list.</returns>
    public static GoGetSslFailure Classify(string? message)
    {
        return message switch
        {
            AuthKeyRequired => GoGetSslFailure.AuthenticationRequired,
            WrongCredentials => GoGetSslFailure.AuthenticationFailed,
            OrderNotFound or InvalidOrderCode => GoGetSslFailure.NotFound,
            ProductIdRequired or PeriodUnsupportedCode => GoGetSslFailure.ProductUnknown,
            CsrInvalid => GoGetSslFailure.CsrInvalid,
            NotReissuableCode => GoGetSslFailure.NotReissuable,
            _ => GoGetSslFailure.Other,
        };
    }
}
