using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Domain;

/// <summary>Splitting a domain name the way REG.RU addresses it.</summary>
public sealed class RegRuDomainNameTests
{
    /// <summary>A name splits into its first label and the suffix after it.</summary>
    /// <param name="name">The name.</param>
    /// <param name="label">The expected label.</param>
    /// <param name="tld">The expected suffix.</param>
    [Theory]
    [InlineData("example.am", "example", "am")]
    [InlineData("example.co.uk", "example", "co.uk")]
    [InlineData(" example.com.am ", "example", "com.am")]
    public void Parse_SplitsTheFirstLabelFromTheSuffix(string name, string label, string tld)
    {
        var parsed = RegRuDomainName.Parse(name);

        parsed.Should().Be(new RegRuDomainName(label, tld));
        parsed.Present().Full.Should().Be($"{label}.{tld}");
    }

    /// <summary>A name is written in lower case, so a name in capitals is the same domain.</summary>
    /// <param name="name">The name.</param>
    /// <param name="full">The expected normalized name.</param>
    [Theory]
    [InlineData("Example.AM", "example.am")]
    [InlineData("EXAMPLE.Com.Am", "example.com.am")]
    public void Parse_WritesTheNameInLowerCase(string name, string full)
    {
        RegRuDomainName.Parse(name).Present().Full.Should().Be(full);
    }

    /// <summary>
    /// A label in the Cyrillic script, or any other non ASCII script, is converted to its ASCII form, whatever its
    /// case, so check, register, transfer and renew use one name.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="full">The expected normalized name.</param>
    [Theory]
    [InlineData("example.\u0570\u0561\u0575", "example.xn--y9a3aq")]
    [InlineData("Example.\u0540\u0531\u0545", "example.xn--y9a3aq")]
    [InlineData("example.xn--p1ai", "example.xn--p1ai")]
    [InlineData("B\u00fccher.am", "xn--bcher-kva.am")]
    public void Parse_ConvertsANonAsciiLabelToItsAsciiForm(string name, string full)
    {
        var parsed = RegRuDomainName.Parse(name).Present();

        parsed.Full.Should().Be(full);
        parsed.Tld.Should().Be(full[(full.IndexOf('.') + 1)..]);
    }

    /// <summary>A name whose label breaks the label rules is not a name.</summary>
    /// <param name="name">The text.</param>
    [Theory]
    [InlineData("-example.am")]
    [InlineData("example-.am")]
    [InlineData("exa_mple.am")]
    [InlineData("exa/mple.am")]
    [InlineData("example.a m")]
    public void Parse_WithALabelThatBreaksTheRules_IsNull(string name)
    {
        RegRuDomainName.Parse(name).Should().BeNull();
    }

    /// <summary>A label of 63 characters is the longest, and a name of more than 253 characters is too long.</summary>
    [Fact]
    public void Parse_EnforcesTheLengthLimits()
    {
        var longest = new string('a', RegRuDomainName.MaxLabelLength);
        var tooLongLabel = new string('a', RegRuDomainName.MaxLabelLength + 1);
        var labels = string.Join('.', Enumerable.Repeat(longest, 5));

        RegRuDomainName.Parse($"{longest}.am").Should().NotBeNull();
        RegRuDomainName.Parse($"{tooLongLabel}.am").Should().BeNull();
        RegRuDomainName.Parse(labels).Should().BeNull();
    }

    /// <summary>The zones of the Russian registry are told apart, in their ASCII form, from every other zone.</summary>
    /// <param name="name">The name.</param>
    /// <param name="russian">Whether the name is in a Russian zone.</param>
    [Theory]
    [InlineData("example.ru", true)]
    [InlineData("example.su", true)]
    [InlineData("example.рф", true)]
    [InlineData("example.com", false)]
    [InlineData("example.com.ru", false)]
    [InlineData("example.net", false)]
    public void IsRussianZone_TellsTheZonesOfTheRussianRegistry(string name, bool russian)
    {
        RegRuDomainName.Parse(name).Present().IsRussianZone.Should().Be(russian);
    }

    /// <summary>Normalizing gives the same text a name is compared in, and nothing for a text that is not a name.</summary>
    [Fact]
    public void Normalize_WritesTheComparedForm()
    {
        RegRuDomainName.Normalize(" Example.AM ").Should().Be("example.am");
        RegRuDomainName.Normalize("nodots").Should().BeNull();
        RegRuDomainName.Normalize(null).Should().BeNull();
    }

    /// <summary>Text that is not a name with a label and a suffix is not a name.</summary>
    /// <param name="name">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("nodots")]
    [InlineData(".am")]
    [InlineData("example.")]
    [InlineData("a..am")]
    [InlineData("exa mple.am")]
    public void Parse_WithTextThatIsNotAName_IsNull(string? name)
    {
        RegRuDomainName.Parse(name).Should().BeNull();
    }
}
