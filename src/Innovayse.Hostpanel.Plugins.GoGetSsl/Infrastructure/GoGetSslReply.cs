using System.Net;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure;

/// <summary>The successful answer to a call, read completely within the limits.</summary>
/// <param name="Status">The HTTP status, always a success.</param>
/// <param name="Text">The body.</param>
internal sealed record GoGetSslReply(HttpStatusCode Status, string Text)
{
    /// <summary>Prints the status only: the body can hold a certificate, a CSR or contact data.</summary>
    /// <returns>The description.</returns>
    public override string ToString()
    {
        return $"GoGetSslReply {{ Status = {(int)Status} }}";
    }
}
