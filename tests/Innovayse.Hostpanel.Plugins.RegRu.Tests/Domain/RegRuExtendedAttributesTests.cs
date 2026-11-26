using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;
using Innovayse.Hostpanel.Plugins.RegRu.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Domain;

/// <summary>
/// The extended attributes REG.RU takes: the Russian zones ask for the details of a person or an organisation, every
/// other zone takes none, and an attribute with no field is refused instead of dropped.
/// </summary>
public sealed class RegRuExtendedAttributesTests
{
    /// <summary>The international domain of the tests.</summary>
    private static readonly RegRuDomainName International = RegRuDomainName.Parse("example.com").Present();

    /// <summary>The Russian zone domain of the tests.</summary>
    private static readonly RegRuDomainName Russian = RegRuDomainName.Parse("example.ru").Present();

    /// <summary>An organisation attribute set that holds the required names. Invented.</summary>
    private static readonly Dictionary<string, string> OrganizationAttributes = new()
    {
        ["org_r"] = "ООО Пример",
        ["code"] = "7701234567",
        ["address_r"] = "119002, Москва, ул. Пример, 1",
        ["address_r_city"] = "Москва",
    };

    /// <summary>A zone with no Russian rules takes no attribute at all.</summary>
    [Fact]
    public void Check_ForAnInternationalZone_AcceptsNoAttributes()
    {
        var none = new Dictionary<string, string>();

        RegRuExtendedAttributes.Check(International, RegRuSamples.Contact, none).Should().Be(RegRuAttributeCheck.Accepted);
        RegRuExtendedAttributes.Check(International, RegRuSamples.Contact, RegRuSamples.PersonAttributes)
            .Should().Be(RegRuAttributeCheck.Unsupported);
    }

    /// <summary>A person of a Russian zone needs the name in Russian, the passport and the birth date.</summary>
    [Fact]
    public void Check_ForAPersonOfARussianZone_NeedsTheThreeDetails()
    {
        RegRuExtendedAttributes.Check(Russian, RegRuSamples.Contact, RegRuSamples.PersonAttributes)
            .Should().Be(RegRuAttributeCheck.Accepted);
        RegRuExtendedAttributes.Check(Russian, RegRuSamples.Contact, new Dictionary<string, string>())
            .Should().Be(RegRuAttributeCheck.Incomplete);
        RegRuExtendedAttributes.Check(
            Russian,
            RegRuSamples.Contact,
            new Dictionary<string, string>(RegRuSamples.PersonAttributes) { ["birth_date"] = " " })
            .Should().Be(RegRuAttributeCheck.Incomplete);
    }

    /// <summary>An attribute REG.RU has no field for makes the contact unsupported, whichever zone it is in.</summary>
    [Fact]
    public void Check_WithAnUnknownAttribute_IsUnsupported()
    {
        var attributes = new Dictionary<string, string>(RegRuSamples.PersonAttributes) { ["shoe-size"] = "42" };

        RegRuExtendedAttributes.Check(Russian, RegRuSamples.Contact, attributes).Should().Be(RegRuAttributeCheck.Unsupported);
    }

    /// <summary>An organisation of a Russian zone needs its name in Russian, its tax code and its legal address.</summary>
    [Fact]
    public void Check_ForAnOrganisationOfARussianZone_NeedsItsOwnDetails()
    {
        var organisation = RegRuSamples.Contact with { Organization = "Example LLC" };

        RegRuExtendedAttributes.Check(Russian, organisation, OrganizationAttributes).Should().Be(RegRuAttributeCheck.Accepted);
        RegRuExtendedAttributes.Check(Russian, organisation, RegRuSamples.PersonAttributes)
            .Should().Be(RegRuAttributeCheck.Unsupported, "the passport of a person is no detail of an organisation");
    }

    /// <summary>A contact with an organisation is an organisation, and one without is a person.</summary>
    [Fact]
    public void IsOrganization_ReadsTheOrganisationOfTheContact()
    {
        RegRuExtendedAttributes.IsOrganization(RegRuSamples.Contact).Should().BeFalse();
        RegRuExtendedAttributes.IsOrganization(RegRuSamples.Contact with { Organization = " " }).Should().BeFalse();
        RegRuExtendedAttributes.IsOrganization(RegRuSamples.Contact with { Organization = "Example LLC" }).Should().BeTrue();
    }

    /// <summary>The birth date the host sends as <c>yyyy-MM-dd</c> is written the way REG.RU takes it.</summary>
    [Fact]
    public void ToWireValue_ForTheBirthDate_WritesDayMonthYear()
    {
        RegRuExtendedAttributes.ToWireValue("birth_date", "1980-11-07").Should().Be("07.11.1980");
        RegRuExtendedAttributes.ToWireValue("birth_date", " 2001-02-03 ").Should().Be("03.02.2001");
    }

    /// <summary>A birth date that is not in the host's format, and every other attribute, go on as they are.</summary>
    [Fact]
    public void ToWireValue_ForAnythingElse_KeepsTheValue()
    {
        RegRuExtendedAttributes.ToWireValue("birth_date", "07.11.1980").Should().Be("07.11.1980");
        RegRuExtendedAttributes.ToWireValue("birth_date", "1980-13-45").Should().Be("1980-13-45");
        RegRuExtendedAttributes.ToWireValue("passport", "1980-11-07").Should().Be("1980-11-07");
    }
}
