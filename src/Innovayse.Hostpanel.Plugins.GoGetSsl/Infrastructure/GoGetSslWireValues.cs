using System.Globalization;
using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure;

/// <summary>
/// Reads the members GoGetSSL writes in more than one JSON form. Its documentation shows the same member as a number in
/// one answer and as text in another (<c>"order_id": 1332864</c> and <c>"order_id": "1014161"</c>, <c>"status": 1</c>
/// and <c>"status": "1"</c>, <c>"san_enabled": 1</c> and <c>"wildcard_san_enabled": "0"</c>), so these members are read
/// from either form, and from nothing else.
/// </summary>
internal static class GoGetSslWireValues
{
    /// <summary>The text of a flag that is set.</summary>
    private const string FlagOn = "1";

    /// <summary>Reads a member as text: a string as it is, a number as its JSON text.</summary>
    /// <param name="element">The member; undefined when absent.</param>
    /// <returns>The text, or <see langword="null"/> for any other form.</returns>
    public static string? Text(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Number => element.GetRawText(),
            _ => null,
        };
    }

    /// <summary>Reads a flag: <c>true</c>, <c>1</c> or <c>"1"</c> is set; everything else is not.</summary>
    /// <param name="element">The member; undefined when absent.</param>
    /// <returns><see langword="true"/> when the flag is set.</returns>
    public static bool Flag(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.Number or JsonValueKind.String => string.Equals(Text(element), FlagOn, StringComparison.Ordinal),
            _ => false,
        };
    }

    /// <summary>Reads a whole number written as a number or as text.</summary>
    /// <param name="element">The member; undefined when absent.</param>
    /// <returns>The number, or <see langword="null"/> when the member is not a whole number.</returns>
    public static int? Count(JsonElement element)
    {
        var text = Text(element);
        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : null;
    }

    /// <summary>Reads an amount written as a number or as text.</summary>
    /// <param name="element">The member; undefined when absent.</param>
    /// <returns>The amount, or <see langword="null"/> when the member is not a non negative decimal number.</returns>
    public static decimal? Money(JsonElement element)
    {
        var text = Text(element);
        return decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) ? value : null;
    }
}
