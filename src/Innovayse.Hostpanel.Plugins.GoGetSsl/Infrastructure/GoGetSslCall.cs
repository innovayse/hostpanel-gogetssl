namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure;

/// <summary>One call to the API, described before it is sent. Its query and form may hold secrets; a call is never logged or printed whole.</summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Operation">The label of the call, one of <c>GoGetSslOperations</c>, used in log lines and exception messages.</param>
/// <param name="Path">The path below <c>/api/</c>.</param>
/// <param name="Query">The query arguments in clear text, the auth key among them.</param>
/// <param name="Form">The form fields of a POST, or <see langword="null"/> for none.</param>
internal sealed record GoGetSslCall(
    HttpMethod Method,
    string Operation,
    string Path,
    IReadOnlyList<KeyValuePair<string, string>> Query,
    IReadOnlyList<KeyValuePair<string, string>>? Form)
{
    /// <summary>Prints the label only, so a call that reaches a log line or an assertion message never shows a secret.</summary>
    /// <returns>The label.</returns>
    public override string ToString()
    {
        return $"GoGetSslCall {{ Operation = {Operation} }}";
    }
}
