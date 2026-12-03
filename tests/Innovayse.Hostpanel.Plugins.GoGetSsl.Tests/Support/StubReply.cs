using System.Net;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Tests.Support;

/// <summary>
/// One answer the stub GoGetSSL API gives to a route.
/// </summary>
/// <param name="Status">The HTTP status.</param>
/// <param name="Body">The body; empty for none.</param>
/// <param name="Throws">The fault to throw instead of answering, or <see langword="null"/> to answer.</param>
/// <param name="RedirectTo">The address the answer says it finally came from, or <see langword="null"/> for the request's own.</param>
internal sealed record StubReply(HttpStatusCode Status, string Body, Exception? Throws = null, Uri? RedirectTo = null);
