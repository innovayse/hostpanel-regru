using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;
using Innovayse.Hostpanel.Plugins.RegRu.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Domain;

/// <summary>
/// The registry data of the international zones that ask for it: each family of zones takes the attributes REG.RU names
/// for it, needs the ones that are required, and refuses an attribute that belongs to another family.
/// </summary>
public sealed class RegRuZoneAttributesTests
{
    /// <summary>Builds the attributes by name.</summary>
    /// <param name="names">The names; each gets a value.</param>
    /// <returns>The attributes.</returns>
    private static Dictionary<string, string> Attributes(params string[] names)
    {
        return names.ToDictionary(name => name, _ => "value");
    }

    /// <summary>Checks the attributes against a domain.</summary>
    /// <param name="domain">The domain.</param>
    /// <param name="attributes">The attributes.</param>
    /// <returns>What the check found.</returns>
    private static RegRuAttributeCheck Check(string domain, Dictionary<string, string> attributes)
    {
        return RegRuExtendedAttributes.Check(RegRuDomainName.Parse(domain).Present(), RegRuSamples.Contact, attributes);
    }

    /// <summary>A <c>.us</c> domain needs the purpose and the category, and nothing else.</summary>
    [Fact]
    public void Check_ForAnAmericanDomain_NeedsThePurposeAndTheCategory()
    {
        Check("example.us", Attributes("RselnexusAppPurpose", "RselnexusCategory")).Should().Be(RegRuAttributeCheck.Accepted);
        Check("example.us", Attributes("RselnexusAppPurpose")).Should().Be(RegRuAttributeCheck.Incomplete);
        Check("example.us", Attributes("RselnexusAppPurpose", "RselnexusCategory", "pro_profession"))
            .Should().Be(RegRuAttributeCheck.Unsupported);
    }

    /// <summary>A <c>.pro</c> domain needs the profession.</summary>
    [Fact]
    public void Check_ForAProfessionalDomain_NeedsTheProfession()
    {
        Check("example.pro", Attributes("pro_profession")).Should().Be(RegRuAttributeCheck.Accepted);
        Check("example.pro", []).Should().Be(RegRuAttributeCheck.Incomplete);
    }

    /// <summary>A <c>.lv</c> or <c>.ro</c> domain takes the registration data but does not need it.</summary>
    /// <param name="domain">The domain.</param>
    [Theory]
    [InlineData("example.lv")]
    [InlineData("example.ro")]
    public void Check_ForALatvianOrRomanianDomain_TakesTheRegistrationDataAsOptional(string domain)
    {
        Check(domain, []).Should().Be(RegRuAttributeCheck.Accepted);
        Check(domain, Attributes("idnumber", "vatid", "registrant_type")).Should().Be(RegRuAttributeCheck.Accepted);
        Check(domain, Attributes("srvloc_city")).Should().Be(RegRuAttributeCheck.Unsupported);
    }

    /// <summary>A Cyrillic zone of the site and online kind needs the Cyrillic name and address of every role.</summary>
    /// <param name="domain">The domain, in its ASCII form.</param>
    [Theory]
    [InlineData("example.xn--80aswg")]
    [InlineData("example.xn--80asehdb")]
    public void Check_ForACyrillicZone_NeedsTheCyrillicFieldsOfEveryRole(string domain)
    {
        var complete = new[] { "o", "a", "t", "b" }
            .SelectMany(role => new[] { "first_name_r", "last_name_r", "company_r", "city_r", "addr_r" }.Select(field => $"{role}_{field}"))
            .ToArray();

        Check(domain, Attributes(complete)).Should().Be(RegRuAttributeCheck.Accepted);
        Check(domain, Attributes(complete[..^1])).Should().Be(RegRuAttributeCheck.Incomplete);
    }

    /// <summary>Every zone of Kazakhstan needs the address of the server and the purpose, whatever its second level.</summary>
    /// <param name="domain">The domain.</param>
    [Theory]
    [InlineData("example.kz")]
    [InlineData("example.com.kz")]
    [InlineData("example.org.kz")]
    public void Check_ForAKazakhDomain_NeedsTheServerAddressAndThePurpose(string domain)
    {
        Check(domain, Attributes("srvloc_state", "srvloc_city", "srvloc_street", "reg_purpose")).Should().Be(RegRuAttributeCheck.Accepted);
        Check(domain, Attributes("srvloc_state", "srvloc_city", "srvloc_street")).Should().Be(RegRuAttributeCheck.Incomplete);
    }

    /// <summary>A <c>.jobs</c> domain needs the company and the job.</summary>
    [Fact]
    public void Check_ForAJobsDomain_NeedsTheCompanyAndTheJob()
    {
        var all = Attributes("company_url", "ind_classification", "hra_name", "job_title", "admin_type");

        Check("example.jobs", all).Should().Be(RegRuAttributeCheck.Accepted);
        Check("example.jobs", Attributes("company_url")).Should().Be(RegRuAttributeCheck.Incomplete);
    }

    /// <summary>A <c>.es</c> domain needs the legal form and the identification of each role.</summary>
    [Fact]
    public void Check_ForASpanishDomain_NeedsTheLegalFormAndTheIdentificationOfEveryRole()
    {
        var complete = new[] { "o", "a", "t", "b" }
            .SelectMany(role => new[] { "es_form_juridica", "es_identificacion", "es_tipo_identificacion" }.Select(field => $"{role}_{field}"))
            .ToArray();

        Check("example.es", Attributes(complete)).Should().Be(RegRuAttributeCheck.Accepted);
        Check("example.es", Attributes(complete[..^1])).Should().Be(RegRuAttributeCheck.Incomplete);
    }

    /// <summary>A zone with no registry data of its own still takes none, and a blank value does not count as present.</summary>
    [Fact]
    public void Check_ForAnOrdinaryZone_TakesNoAttributeAndABlankValueIsMissing()
    {
        Check("example.net", []).Should().Be(RegRuAttributeCheck.Accepted);
        Check("example.net", Attributes("pro_profession")).Should().Be(RegRuAttributeCheck.Unsupported);
        RegRuExtendedAttributes.Check(
            RegRuDomainName.Parse("example.pro").Present(),
            RegRuSamples.Contact,
            new Dictionary<string, string> { ["pro_profession"] = " " }).Should().Be(RegRuAttributeCheck.Incomplete);
    }
}
