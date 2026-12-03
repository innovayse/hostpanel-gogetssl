using Hostpanel.Sdk.Plugins.Provisioning;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Tests.Support;

/// <summary>
/// The fake of the host's transport: it hands the plugin a client that talks to the stub GoGetSSL API and records
/// which kind of client the plugin asked for, so a test can prove the plugin asks for the per-server client that keeps
/// certificate validation under the operator's control.
/// </summary>
internal sealed class FakePanelTransport : IPanelTransport
{
    /// <summary>
    /// The handler every client talks to.
    /// </summary>
    private readonly HttpMessageHandler _server;

    /// <summary>
    /// Initializes the transport.
    /// </summary>
    /// <param name="server">The handler every client talks to.</param>
    public FakePanelTransport(HttpMessageHandler server)
    {
        _server = server;
    }

    /// <summary>
    /// Gets how many clients the plugin asked for without naming a server.
    /// </summary>
    public int PlainClients { get; private set; }

    /// <summary>
    /// Gets the server records the plugin asked a per-server client for, in order.
    /// </summary>
    public List<PanelServerConnection> ServerClients { get; } = [];

    /// <inheritdoc/>
    public HttpClient CreateClient()
    {
        PlainClients++;
        return new HttpClient(_server, disposeHandler: false);
    }

    /// <inheritdoc/>
    public HttpClient CreateClient(PanelServerConnection server)
    {
        ServerClients.Add(server);
        return new HttpClient(_server, disposeHandler: false);
    }
}
