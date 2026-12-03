using System.Text.Json;
using Hostpanel.Sdk.Plugins.Certificates;
using Hostpanel.Sdk.Plugins.Manifest;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Application;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Tests;

/// <summary>The shipped <c>plugin.json</c> agrees with the code.</summary>
public sealed class PluginManifestTests
{
    /// <summary>Reads the manifest copied beside the test assembly.</summary>
    /// <returns>The parsed manifest; the caller disposes it.</returns>
    private static JsonDocument Load()
    {
        return JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "plugin.json")));
    }

    /// <summary>Tells whether the shipped manifest lists a capability.</summary>
    /// <param name="capability">The capability, a value of <see cref="PluginCapabilities"/>.</param>
    /// <returns><see langword="true"/> when the manifest lists it.</returns>
    internal static bool Declares(string capability)
    {
        using var manifest = Load();
        return manifest.RootElement.GetProperty("capabilities").EnumerateArray().Any(item => item.GetString() == capability);
    }

    /// <summary>The id, type, entry point and version are the code's.</summary>
    [Fact]
    public void Manifest_NamesTheProviderAndItsVersion()
    {
        using var manifest = Load();
        var root = manifest.RootElement;

        Assert.Equal(GoGetSslProvisioningProvider.PluginId, root.GetProperty("id").GetString());
        Assert.Equal("Provisioning", root.GetProperty("type").GetString());
        Assert.Equal(typeof(GoGetSslProvisioningProvider).FullName, root.GetProperty("entryPoint").GetString());
        Assert.Equal(
            typeof(GoGetSslProvisioningProvider).Assembly.GetName().Version?.ToString(3),
            root.GetProperty("version").GetString());
    }

    /// <summary>The manifest declares the certificate capability, which the provider implements, and nothing else.</summary>
    [Fact]
    public void Manifest_DeclaresTheCertificateCapability()
    {
        using var manifest = Load();

        var capabilities = manifest.RootElement.GetProperty("capabilities").EnumerateArray().Select(item => item.GetString()).ToArray();

        Assert.Equal(new[] { PluginCapabilities.Certificate }, capabilities);
        Assert.True(typeof(IProvisioningCertificatePlugin).IsAssignableFrom(typeof(GoGetSslProvisioningProvider)));
    }

    /// <summary>GoGetSSL has no revocation call, so the manifest does not declare certificate revocation.</summary>
    [Fact]
    public void Manifest_DoesNotDeclareRevoke()
    {
        Assert.False(Declares(PluginCapabilities.CertificateRevoke));
    }

    /// <summary>Every setting the code reads is declared, required, and nothing else is declared.</summary>
    [Fact]
    public void Manifest_DeclaresEveryContactSetting()
    {
        using var manifest = Load();

        var declared = manifest.RootElement.GetProperty("settings").EnumerateArray()
            .Select(setting => setting.GetProperty("key").GetString())
            .Order()
            .ToArray();
        var read = typeof(GoGetSslConfigKeys).GetFields()
            .Select(field => (string?)field.GetValue(null))
            .Order()
            .ToArray();

        Assert.Equal(read, declared);
        Assert.All(manifest.RootElement.GetProperty("settings").EnumerateArray(), setting => Assert.True(setting.GetProperty("required").GetBoolean()));
    }
}
