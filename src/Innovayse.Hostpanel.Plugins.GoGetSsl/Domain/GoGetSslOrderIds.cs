using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;

/// <summary>
/// The rule of a GoGetSSL order id: 1 to <see cref="MaxLength"/> ASCII digits, so it always fits a <see cref="long"/>.
/// A provisioning reference that breaks it cannot be an order of this plugin, so it is answered as not found without a
/// call, and it never reaches an address.
/// </summary>
public static class GoGetSslOrderIds
{
    /// <summary>The most digits of an order id.</summary>
    public const int MaxLength = 18;

    /// <summary>Tells whether a text is an order id.</summary>
    /// <param name="value">The text.</param>
    /// <returns><see langword="true"/> for 1 to <see cref="MaxLength"/> ASCII digits.</returns>
    public static bool IsValid(string? value)
    {
        return value is { Length: > 0 and <= MaxLength } && value.All(char.IsAsciiDigit);
    }

    /// <summary>Tells whether one order id is newer, that is greater, than another.</summary>
    /// <param name="orderId">The order id to test; must be valid.</param>
    /// <param name="than">The order id to compare with; must be valid.</param>
    /// <returns><see langword="true"/> when <paramref name="orderId"/> is greater.</returns>
    /// <exception cref="ArgumentException">One of the ids is not valid.</exception>
    public static bool IsNewer(string orderId, string than)
    {
        if (!IsValid(orderId) || !IsValid(than))
        {
            throw new ArgumentException("An order id is not valid.");
        }

        return long.Parse(orderId, NumberStyles.None, CultureInfo.InvariantCulture)
            > long.Parse(than, NumberStyles.None, CultureInfo.InvariantCulture);
    }
}
