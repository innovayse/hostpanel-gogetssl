namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Tests.Support;

/// <summary>
/// One request the plugin sent to the stub GoGetSSL API, captured for assertions.
/// </summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Address">The absolute address.</param>
/// <param name="Headers">Every request and content header, the values joined by commas.</param>
/// <param name="Body">The body; empty for none.</param>
internal sealed record RecordedRequest(
    HttpMethod Method,
    Uri Address,
    IReadOnlyDictionary<string, string> Headers,
    string Body)
{
    /// <summary>
    /// Gets the escaped path of the address.
    /// </summary>
    public string Path => Address.AbsolutePath;
}
