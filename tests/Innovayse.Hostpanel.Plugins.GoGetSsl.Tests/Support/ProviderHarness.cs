using System.Net;
using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Application;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Tests.Support;

/// <summary>
/// The provider wired the way the host wires it, with the real classes and only the outside replaced: the stub GoGetSSL
/// API behind a fake transport, an in-memory plugin store, a recording logger and a clock the test controls. It is the
/// one place a provider is built in the tests, and it also builds the contexts the tests send and queues common replies.
/// </summary>
internal sealed class ProviderHarness
{
    /// <summary>The reseller user name of the saved server; synthetic.</summary>
    public const string User = "reseller@example.test";

    /// <summary>The API password of the saved server; synthetic, and a secret the plugin must never log.</summary>
    public const string Password = "sample-api-pass-31c8";

    /// <summary>The service reference of the sample order.</summary>
    public const string Reference = "svc-42-a1";

    /// <summary>The approver address of the sample e-mail validation; personal data the plugin must not log.</summary>
    public const string Approver = "admin@example.test";

    /// <summary>The e-mail address of the reseller contact in the settings; personal data the plugin must not log.</summary>
    public const string ContactEmail = "ssl-desk@example.test";

    /// <summary>The path prefix of every API call.</summary>
    public const string Api = "/api/";

    /// <summary>The moment the clock starts at.</summary>
    public static readonly DateTimeOffset Now = new(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);

    /// <summary>Initializes the harness with complete contact settings.</summary>
    public ProviderHarness()
        : this(CompleteSettings())
    {
    }

    /// <summary>Initializes the harness.</summary>
    /// <param name="settings">The plugin settings by key, as the operator saved them.</param>
    public ProviderHarness(IReadOnlyDictionary<string, string?> settings)
    {
        Stub = new StubHttpServer();
        Transport = new FakePanelTransport(Stub);
        Log = new RecordingLogger<GoGetSslProvisioningProvider>();
        Clock = new FakeTimeProvider(Now);
        Store = new InMemoryPluginStore();
        Csr = TestCertificates.Csr();
        var configuration = settings.ToDictionary(
            pair => "integration:" + GoGetSslProvisioningProvider.PluginId + ":" + pair.Key,
            pair => pair.Value);
        Provider = new GoGetSslProvisioningProvider(
            new ConfigurationBuilder().AddInMemoryCollection(configuration).Build(),
            Log,
            Transport,
            Store,
            Clock);
    }

    /// <summary>Gets the stub GoGetSSL API.</summary>
    public StubHttpServer Stub { get; }

    /// <summary>Gets the fake transport.</summary>
    public FakePanelTransport Transport { get; }

    /// <summary>Gets the logger the provider writes to.</summary>
    public RecordingLogger<GoGetSslProvisioningProvider> Log { get; }

    /// <summary>Gets the clock.</summary>
    public FakeTimeProvider Clock { get; }

    /// <summary>Gets the plugin store.</summary>
    public InMemoryPluginStore Store { get; }

    /// <summary>Gets the CSR of the sample order, made for this harness.</summary>
    public string Csr { get; }

    /// <summary>Gets the provider under test.</summary>
    public GoGetSslProvisioningProvider Provider { get; }

    /// <summary>Builds complete, valid contact settings.</summary>
    /// <returns>The settings.</returns>
    public static Dictionary<string, string?> CompleteSettings()
    {
        return new Dictionary<string, string?>
        {
            [GoGetSslConfigKeys.ContactFirstName] = "Sample",
            [GoGetSslConfigKeys.ContactLastName] = "Desk",
            [GoGetSslConfigKeys.ContactTitle] = "IT Manager",
            [GoGetSslConfigKeys.ContactEmail] = ContactEmail,
            [GoGetSslConfigKeys.ContactPhone] = "+374 10 000000",
            [GoGetSslConfigKeys.ContactCity] = "Yerevan",
            [GoGetSslConfigKeys.ContactCountry] = "AM",
        };
    }

    /// <summary>Builds the saved server record of the reseller account.</summary>
    /// <param name="host">The host name.</param>
    /// <param name="useSsl">The SSL setting.</param>
    /// <param name="password">The API password.</param>
    /// <returns>The server.</returns>
    public static PanelServerConnection Server(string host = "my.gogetssl.com", bool useSsl = true, string? password = Password)
    {
        return new PanelServerConnection(7, "gogetssl-one", host, null, null, useSsl, User, null, null, null, password);
    }

    /// <summary>Builds the context of an operation on one order.</summary>
    /// <param name="orderId">The provisioning reference: the order id.</param>
    /// <returns>The context.</returns>
    public static PanelAccountContext On(string orderId = GoGetSslSamples.OrderId)
    {
        return new PanelAccountContext(Server(), new PanelService(42, orderId));
    }

    /// <summary>Builds the context of a cancel or a revoke.</summary>
    /// <param name="orderId">The provisioning reference: the order id.</param>
    /// <returns>The context.</returns>
    public static CertificateActionContext Action(string orderId = GoGetSslSamples.OrderId)
    {
        return new CertificateActionContext(Server(), new PanelService(42, orderId), "Service terminated");
    }

    /// <summary>Builds the full path of an API call.</summary>
    /// <param name="path">The path below <c>/api/</c>.</param>
    /// <returns>The path.</returns>
    public static string Path(string path)
    {
        return Api + path;
    }

    /// <summary>Builds an order of the DV product 31 for 12 months with HTTP validation and one additional name.</summary>
    /// <param name="reference">The service reference.</param>
    /// <param name="dcv">The validation, or <see langword="null"/> for HTTP.</param>
    /// <param name="sans">The additional names, or <see langword="null"/> for <c>www.example.test</c>.</param>
    /// <param name="organization">The organization of an organization validation order, or <see langword="null"/> for none.</param>
    /// <returns>The context.</returns>
    public CertificateOrderContext Order(
        string reference = Reference,
        CertificateDcvChoice? dcv = null,
        IReadOnlyList<string>? sans = null,
        CertificateOrganizationContact? organization = null)
    {
        return new CertificateOrderContext(
            Server(),
            new PanelService(42, null),
            reference,
            new PanelClientRef("client-9", "client@example.test", "Sample Client"),
            "31",
            12,
            Csr,
            "example.test",
            sans ?? ["www.example.test"],
            dcv ?? new CertificateDcvChoice(CertificateDcvMethod.Http, null),
            organization);
    }

    /// <summary>Builds the sample organization, whose contact person is named only in full.</summary>
    /// <returns>The organization.</returns>
    public static CertificateOrganizationContact Organization()
    {
        return new CertificateOrganizationContact(
            "Example LLC",
            "1 Main Street",
            "Yerevan",
            null,
            "0010",
            "AM",
            "+374 10 000000",
            "Anna Maria Petrosyan",
            "anna@example.test",
            "+374 10 000001");
    }

    /// <summary>Queues a successful login.</summary>
    /// <returns>The harness, for chaining.</returns>
    public ProviderHarness WithLogin()
    {
        Stub.Reply(HttpMethod.Post, Path("auth"), HttpStatusCode.OK, GoGetSslSamples.Auth);
        return this;
    }

    /// <summary>Queues the order listing.</summary>
    /// <param name="orders">The orders, newest first.</param>
    /// <returns>The harness, for chaining.</returns>
    public ProviderHarness WithOrders(params (string Id, string Status)[] orders)
    {
        Stub.Reply(HttpMethod.Get, Path("orders/ssl/all"), HttpStatusCode.OK, GoGetSslSamples.OrderList(orders));
        return this;
    }

    /// <summary>Queues a successful order of the sample, answered as order 1332864 and processing.</summary>
    /// <returns>The harness, for chaining.</returns>
    public ProviderHarness WithOrderAccepted()
    {
        WithLogin().WithOrders(("1300000", "active"));
        Stub.Reply(HttpMethod.Post, Path("orders/add_ssl_order"), HttpStatusCode.OK, GoGetSslSamples.OrderPlaced);
        WithProcessing(GoGetSslSamples.OrderId);
        return this;
    }

    /// <summary>Queues the status of a processing order with the sample's CSR.</summary>
    /// <param name="orderId">The order id.</param>
    /// <param name="csr">The CSR the order holds, or <see langword="null"/> for the sample's.</param>
    /// <returns>The harness, for chaining.</returns>
    public ProviderHarness WithProcessing(string orderId, string? csr = null)
    {
        Stub.Reply(
            HttpMethod.Get,
            Path("orders/status/" + orderId),
            HttpStatusCode.OK,
            GoGetSslSamples.Status(GoGetSslSamples.StatusProcessing, orderId, csr: csr ?? Csr));
        return this;
    }

    /// <summary>Queues the status of an active order with a generated certificate.</summary>
    /// <param name="orderId">The order id.</param>
    /// <param name="serialNumber">The serial number of the generated certificate.</param>
    /// <returns>The harness, for chaining.</returns>
    public ProviderHarness WithActive(string orderId, out string serialNumber)
    {
        var leaf = TestCertificates.Leaf(out serialNumber);
        Stub.Reply(
            HttpMethod.Get,
            Path("orders/status/" + orderId),
            HttpStatusCode.OK,
            GoGetSslSamples.Status(GoGetSslSamples.StatusActive, orderId, csr: Csr, certificate: leaf, chain: TestCertificates.Intermediate()));
        return this;
    }

    /// <summary>Queues the refusal of an order the account does not hold.</summary>
    /// <param name="orderId">The order id.</param>
    /// <returns>The harness, for chaining.</returns>
    public ProviderHarness WithoutOrder(string orderId)
    {
        Stub.Reply(HttpMethod.Get, Path("orders/status/" + orderId), HttpStatusCode.OK, GoGetSslSamples.InvalidOrder);
        return this;
    }

    /// <summary>Collects every log line the plugin wrote.</summary>
    /// <returns>The log lines joined.</returns>
    public string LoggedText()
    {
        return string.Join("\n", Log.Lines);
    }
}
