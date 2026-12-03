using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Tests;

/// <summary>The GoGetSSL icon is the vendor's own, unaltered, wherever the repository shows it, and the listing images exist.</summary>
public sealed partial class BrandAssetsTests
{
    /// <summary>The SHA-256 of the vendor's app icon (https://www.gogetssl.com/favicon_512x512_website.png), byte for byte.</summary>
    private const string IconDigest = "b22480db228007640ae4c8655f594161cf055b46f3d7ebd59f815d450fcf4802";

    /// <summary>The design sources that show the logo.</summary>
    private static readonly string[] DesignSources =
    [
        "gogetssl-cover.svg",
        "gogetssl-1-hero.svg",
        "gogetssl-2-settings.svg",
        "gogetssl-3-validation.svg",
    ];

    /// <summary>Finds the PNG data URI of an embedded image.</summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex("href=\"data:image/png;base64,([A-Za-z0-9+/=]+)\"", RegexOptions.CultureInvariant)]
    private static partial Regex EmbeddedPng();

    /// <summary>Finds the repository root: the folder holding the solution file.</summary>
    /// <returns>The folder.</returns>
    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && directory.GetFiles("*.sln").Length == 0)
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("The repository root was not found.");
    }

    /// <summary>Hashes bytes.</summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>The lower case hexadecimal SHA-256.</returns>
    private static string Digest(byte[] bytes)
    {
        return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    }

    /// <summary>The icon is the vendor's file, unaltered, and the manifest names it.</summary>
    [Fact]
    public void Icon_TheFile_IsTheVendorsAppIconUnaltered()
    {
        var path = Path.Combine(RepositoryRoot(), "src", "Innovayse.Hostpanel.Plugins.GoGetSsl", "assets", "icon.png");

        Assert.Equal(IconDigest, Digest(File.ReadAllBytes(path)));
    }

    /// <summary>Every design source embeds exactly the vendor's icon bytes.</summary>
    [Fact]
    public void DesignSources_TheEmbeddedLogo_IsTheVendorsIconUnaltered()
    {
        foreach (var name in DesignSources)
        {
            var text = File.ReadAllText(Path.Combine(RepositoryRoot(), "design", name));
            var matches = EmbeddedPng().Matches(text);

            Assert.NotEmpty(matches);
            foreach (Match match in matches)
            {
                Assert.Equal(IconDigest, Digest(Convert.FromBase64String(match.Groups[1].Value)));
            }
        }
    }

    /// <summary>Every design source has its rendered WebP in the screenshots folder, the folder that ships.</summary>
    [Fact]
    public void Screenshots_EveryDesignSource_HasItsWebpImage()
    {
        foreach (var name in DesignSources)
        {
            var image = Path.Combine(RepositoryRoot(), "screenshots", Path.GetFileNameWithoutExtension(name) + ".webp");
            Assert.True(File.Exists(image), image + " is missing");
            Assert.Equal("RIFF", Encoding.ASCII.GetString(File.ReadAllBytes(image), 0, 4));
        }
    }

    /// <summary>The readme names where the logo came from.</summary>
    [Fact]
    public void Readme_TheBrandSection_NamesTheSourceOfTheLogo()
    {
        var readme = File.ReadAllText(Path.Combine(RepositoryRoot(), "README.md"));

        Assert.Contains("https://www.gogetssl.com/favicon_512x512_website.png", readme, StringComparison.Ordinal);
        Assert.Contains("## Brand assets", readme, StringComparison.Ordinal);
        Assert.Contains("## Marketplace listing", readme, StringComparison.Ordinal);
    }
}
