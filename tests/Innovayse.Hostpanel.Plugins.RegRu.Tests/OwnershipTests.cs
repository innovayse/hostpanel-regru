using Innovayse.Hostpanel.Plugins.RegRu.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests;

/// <summary>
/// Who owns and publishes the plugin, pinned in the files that state it: Innovayse is the owner, and the notice names
/// the holder and the Hostpanel contributors whose licence it continues. The licence itself is pinned in
/// <see cref="ReleaseMetadataTests"/>.
/// </summary>
public sealed class OwnershipTests
{
    /// <summary>The notice names the holder, and the Hostpanel contributors for the portions they wrote.</summary>
    [Fact]
    public void Notice_NamesInnovayseAndTheHostpanelContributors()
    {
        var notice = PluginFiles.ReadText("NOTICE");

        notice.Should().Contain("Copyright (c) 2026 Innovayse");
        notice.Should().Contain("Hostpanel contributors");
    }

    /// <summary>The build properties name Innovayse as company, author and copyright holder.</summary>
    [Fact]
    public void BuildProperties_NameInnovayseAsTheOwner()
    {
        var props = PluginFiles.ReadText("Directory.Build.props");

        props.Should().Contain("<Company>Innovayse</Company>");
        props.Should().Contain("<Authors>Innovayse</Authors>");
        props.Should().Contain("<Copyright>Copyright (c) 2026 Innovayse</Copyright>");
        props.Should().Contain("https://github.com/innovayse/hostpanel-regru");
    }

    /// <summary>The README names Innovayse as the owner and publisher.</summary>
    [Fact]
    public void Readme_NamesInnovayseAsTheOwnerAndPublisher()
    {
        PluginFiles.ReadText("README.md").Should().Contain("Owned and published by Innovayse");
    }

    /// <summary>The README carries the source of the brand assets, as the rules for plugin logos ask.</summary>
    [Fact]
    public void Readme_NamesTheSourceOfTheBrandAssets()
    {
        var readme = PluginFiles.ReadText("README.md");

        readme.Should().Contain("## Brand assets");
        readme.Should().Contain("https://showcase-static.reg.ru/_nuxt/static/favicon.CfRoFjU7.ico");
    }
}
