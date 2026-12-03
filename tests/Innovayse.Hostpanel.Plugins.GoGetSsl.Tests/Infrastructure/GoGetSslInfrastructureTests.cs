using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Infrastructure.Storage;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Tests.Infrastructure;

/// <summary>The endpoint and the placement store.</summary>
public sealed class GoGetSslInfrastructureTests
{
    /// <summary>The endpoint builds addresses below <c>https://my.gogetssl.com/api/</c> with escaped arguments and never prints a credential.</summary>
    [Fact]
    public void Endpoint_ResolvesTheDocumentedAddressAndHidesCredentials()
    {
        var endpoint = GoGetSslEndpoint.TryCreate(ProviderHarness.Server());

        Assert.NotNull(endpoint);
        var address = endpoint.Resolve("orders/status/1", [new KeyValuePair<string, string>("auth_key", "a b&c")]);
        Assert.Equal("https://my.gogetssl.com/api/orders/status/1?auth_key=a%20b%26c", address.AbsoluteUri);
        Assert.DoesNotContain(ProviderHarness.Password, endpoint.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(ProviderHarness.Password, endpoint.CredentialId, StringComparison.Ordinal);
    }

    /// <summary>A port other than 443 gets no endpoint.</summary>
    [Fact]
    public void Endpoint_OtherPort_IsRefused()
    {
        var server = ProviderHarness.Server() with { Port = 8443 };

        Assert.Null(GoGetSslEndpoint.TryCreate(server));
    }

    /// <summary>A placement survives a round trip through the store under a key that holds neither the reference in clear nor a forbidden character.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task PlacementStore_RoundTripsUnderAValidKey()
    {
        var store = new InMemoryPluginStore();
        var placements = new GoGetSslPlacementStore(store);
        var reference = "service/42 with spaces";
        var placement = GoGetSslPlacement.Reserve("fp", "example.test", null, "1300000");

        Assert.True(await placements.ReserveAsync(7, reference, placement, CancellationToken.None));
        Assert.False(await placements.ReserveAsync(7, reference, placement, CancellationToken.None));
        await placements.SaveAsync(7, reference, placement.Complete("1332864"), CancellationToken.None);

        Assert.Equal(placement.Complete("1332864"), await placements.FindAsync(7, reference, CancellationToken.None));
        Assert.Null(await placements.FindAsync(8, reference, CancellationToken.None));
        var key = GoGetSslPlacementStore.PlacementKey(7, reference);
        Assert.True(PluginStoreKeys.IsValidKey(key));
        Assert.DoesNotContain("service", key, StringComparison.Ordinal);
    }

    /// <summary>A cancel mark is per account and per order.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task PlacementStore_CancelMark_IsPerOrder()
    {
        var placements = new GoGetSslPlacementStore(new InMemoryPluginStore());

        await placements.MarkCancelRequestedAsync(7, "1332864", CancellationToken.None);

        Assert.True(await placements.IsCancelRequestedAsync(7, "1332864", CancellationToken.None));
        Assert.False(await placements.IsCancelRequestedAsync(7, "1332865", CancellationToken.None));
    }
}
