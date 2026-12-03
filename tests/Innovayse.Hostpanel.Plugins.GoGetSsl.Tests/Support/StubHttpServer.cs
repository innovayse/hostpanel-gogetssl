using System.Net;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Tests.Support;

/// <summary>
/// The stub GoGetSSL API: a message handler that answers each route with the replies a test queued, and
/// records every request. A route is a method and a path, optionally with its query; a request is matched on its path
/// and query first, then on its path alone. Each reply is used once, and the last one of a route stays, so a test that
/// queues one reply answers every repeat with it. A request to a route without a reply fails the test. No network is
/// touched.
/// </summary>
internal sealed class StubHttpServer : HttpMessageHandler
{
    /// <summary>
    /// The replies of each route, keyed by method and path (and query when the test gave one).
    /// </summary>
    private readonly Dictionary<string, Queue<StubReply>> _routes = new(StringComparer.Ordinal);

    /// <summary>
    /// Gets every request, in the order it arrived.
    /// </summary>
    public List<RecordedRequest> Requests { get; } = [];

    /// <summary>
    /// Queues a reply for a route.
    /// </summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="pathAndQuery">The path below the host, for example <c>/api/v1/servers/69</c>, optionally with a query.</param>
    /// <param name="status">The HTTP status.</param>
    /// <param name="body">The body; empty for none.</param>
    /// <returns>The stub, for chaining.</returns>
    public StubHttpServer Reply(HttpMethod method, string pathAndQuery, HttpStatusCode status, string body = "")
    {
        Queue(method, pathAndQuery).Enqueue(new StubReply(status, body));
        return this;
    }

    /// <summary>
    /// Forgets every reply queued for a route, so the next reply a test queues is the first one the route gives.
    /// </summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="pathAndQuery">The path, optionally with a query.</param>
    /// <returns>The stub, for chaining.</returns>
    public StubHttpServer Clear(HttpMethod method, string pathAndQuery)
    {
        _routes.Remove(Key(method, pathAndQuery));
        return this;
    }

    /// <summary>
    /// Queues a dropped connection for a route, as the transport reports it.
    /// </summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="pathAndQuery">The path, optionally with a query.</param>
    /// <returns>The stub, for chaining.</returns>
    public StubHttpServer Drop(HttpMethod method, string pathAndQuery)
    {
        Queue(method, pathAndQuery).Enqueue(new StubReply(
            HttpStatusCode.OK,
            string.Empty,
            new HttpRequestException("connection reset by api.example.test:443")));
        return this;
    }

    /// <summary>
    /// Queues an answer that says it finally came from another address, as a client that followed a redirect reports it.
    /// </summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="pathAndQuery">The path, optionally with a query.</param>
    /// <param name="finalAddress">The address the answer came from.</param>
    /// <param name="body">The body.</param>
    /// <returns>The stub, for chaining.</returns>
    public StubHttpServer Redirected(HttpMethod method, string pathAndQuery, Uri finalAddress, string body)
    {
        Queue(method, pathAndQuery).Enqueue(new StubReply(HttpStatusCode.OK, body, RedirectTo: finalAddress));
        return this;
    }

    /// <summary>
    /// Counts the requests to a path.
    /// </summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="path">The path, without a query.</param>
    /// <returns>The number of requests.</returns>
    public int Count(HttpMethod method, string path)
    {
        return Requests.Count(request => request.Method == method && request.Path == path);
    }

    /// <summary>
    /// Finds the last request to a path.
    /// </summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="path">The path, without a query.</param>
    /// <returns>The request.</returns>
    public RecordedRequest Last(HttpMethod method, string path)
    {
        return Requests.Last(request => request.Method == method && request.Path == path);
    }

    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var address = request.RequestUri!;
        var headers = request.Headers
            .Concat(request.Content?.Headers ?? Enumerable.Empty<KeyValuePair<string, IEnumerable<string>>>())
            .ToDictionary(header => header.Key, header => string.Join(",", header.Value), StringComparer.OrdinalIgnoreCase);
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add(new RecordedRequest(request.Method, address, headers, body));

        var queue = Find(request.Method, address)
            ?? throw new InvalidOperationException($"The stub GoGetSSL API has no reply for {request.Method} {address.PathAndQuery}.");
        var reply = queue.Count > 1 ? queue.Dequeue() : queue.Peek();
        if (reply.Throws is not null)
        {
            throw reply.Throws;
        }

        return new HttpResponseMessage(reply.Status)
        {
            Content = new StringContent(reply.Body, Encoding.UTF8, "application/json"),
            RequestMessage = reply.RedirectTo is null ? request : new HttpRequestMessage(request.Method, reply.RedirectTo),
        };
    }

    /// <summary>
    /// Finds the replies of a request: by path and query first, then by path alone.
    /// </summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="address">The address.</param>
    /// <returns>The replies, or <see langword="null"/> when the route has none.</returns>
    private Queue<StubReply>? Find(HttpMethod method, Uri address)
    {
        if (_routes.TryGetValue(Key(method, address.PathAndQuery), out var exact))
        {
            return exact;
        }

        return _routes.TryGetValue(Key(method, address.AbsolutePath), out var byPath) ? byPath : null;
    }

    /// <summary>
    /// Finds or adds the replies of a route.
    /// </summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="pathAndQuery">The path, optionally with a query.</param>
    /// <returns>The replies.</returns>
    private Queue<StubReply> Queue(HttpMethod method, string pathAndQuery)
    {
        var key = Key(method, pathAndQuery);
        if (!_routes.TryGetValue(key, out var queue))
        {
            queue = new Queue<StubReply>();
            _routes[key] = queue;
        }

        return queue;
    }

    /// <summary>
    /// Builds the key of a route.
    /// </summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="pathAndQuery">The path, optionally with a query.</param>
    /// <returns>The key.</returns>
    private static string Key(HttpMethod method, string pathAndQuery)
    {
        return method.Method + " " + pathAndQuery;
    }
}
