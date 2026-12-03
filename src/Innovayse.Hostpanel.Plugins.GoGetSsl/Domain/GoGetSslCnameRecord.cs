namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;

/// <summary>
/// The CNAME record of a DNS validation as GoGetSSL writes it in one text: <c>&lt;host&gt; CNAME &lt;target&gt;</c>.
/// </summary>
/// <param name="Host">The host name of the record.</param>
/// <param name="Target">The target of the record.</param>
public sealed record GoGetSslCnameRecord(string Host, string Target)
{
    /// <summary>The record type word between the host and the target.</summary>
    private const string RecordType = "CNAME";

    /// <summary>Reads a record text.</summary>
    /// <param name="record">The text, for example <c>_abc.example.test CNAME 123.456.sectigo.example</c>.</param>
    /// <returns>The record, or <see langword="null"/> when the text is not three words with <c>CNAME</c> in the middle.</returns>
    public static GoGetSslCnameRecord? TryParse(string? record)
    {
        if (string.IsNullOrWhiteSpace(record))
        {
            return null;
        }

        var words = record.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length != 3 || !string.Equals(words[1], RecordType, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return new GoGetSslCnameRecord(words[0], words[2]);
    }
}
