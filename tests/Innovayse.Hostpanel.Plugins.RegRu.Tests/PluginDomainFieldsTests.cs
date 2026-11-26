using System.Reflection;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;
using Innovayse.Hostpanel.Plugins.RegRu.Tests.Fixtures;
using Innovayse.Hostpanel.Plugins.RegRu.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests;

/// <summary>
/// The <c>domainFields</c> block of <c>plugin.json</c> against the rules of <see cref="RegRuExtendedAttributes"/>. The
/// host collects and validates the extra registrant fields from the block with <see cref="PluginDomainFieldRules"/>,
/// and the plugin checks the same attributes again before it sends anything, so the two must never drift: for every
/// declared zone and holder the block and the plugin accept the same sets and refuse the same ones.
/// </summary>
public sealed class PluginDomainFieldsTests
{
    /// <summary>A value that passes the pattern of the tax code field. Invented.</summary>
    private const string TaxCodeSample = "7701234567";

    /// <summary>A date the way the host sends a date field. Invented.</summary>
    private const string DateSample = "1980-11-07";

    /// <summary>The operations the plugin checks the attributes of: a registration, a transfer and a contact change.</summary>
    private static readonly PluginDomainOperations[] Operations =
    [
        PluginDomainOperations.Register,
        PluginDomainOperations.Transfer,
        PluginDomainOperations.ContactChange,
    ];

    /// <summary>The domains of the zones the block declares, one spelling of each, with their zone sets.</summary>
    private static readonly string[] DeclaredDomains =
    [
        "example.ru",
        "example.su",
        "example.рф",
        "example.us",
        "example.pro",
        "example.lv",
        "example.ro",
        "example.kz",
        "example.com.kz",
        "example.jobs",
    ];

    /// <summary>The zones that take attributes the block leaves undeclared, so the plugin refuses them as it always did.</summary>
    private static readonly string[] UndeclaredDomains = ["example.xn--80aswg", "example.xn--80asehdb", "example.es"];

    /// <summary>Gets every declared domain with each kind of holder.</summary>
    public static TheoryData<string, PluginDomainHolder> DeclaredCases
    {
        get
        {
            var data = new TheoryData<string, PluginDomainHolder>();
            foreach (var domain in DeclaredDomains)
            {
                data.Add(domain, PluginDomainHolder.Individual);
                data.Add(domain, PluginDomainHolder.Organization);
            }

            return data;
        }
    }

    /// <summary>Finds the fields the host would ask for.</summary>
    /// <param name="domain">The domain.</param>
    /// <param name="holder">The kind of holder.</param>
    /// <param name="operation">The operation.</param>
    /// <returns>The declared fields.</returns>
    private static IReadOnlyList<PluginDomainField> Declared(string domain, PluginDomainHolder holder, PluginDomainOperations operation)
    {
        return PluginDomainFieldRules.Match(ManifestReader.Read(), domain, holder, operation);
    }

    /// <summary>Builds the registrant contact of a kind of holder: only an organisation names one.</summary>
    /// <param name="holder">The kind of holder.</param>
    /// <returns>The contact.</returns>
    private static RegistrarContact Contact(PluginDomainHolder holder)
    {
        return holder == PluginDomainHolder.Organization
            ? RegRuSamples.Contact with { Organization = "Example LLC" }
            : RegRuSamples.Contact;
    }

    /// <summary>Gives a value a field accepts.</summary>
    /// <param name="field">The field.</param>
    /// <returns>The value.</returns>
    private static string ValueFor(PluginDomainField field)
    {
        return field.Type switch
        {
            PluginDomainFieldType.Select => field.Options[0].Value,
            PluginDomainFieldType.Date => DateSample,
            PluginDomainFieldType.Url => "https://example.test",
            _ => field.Pattern is null ? "value" : TaxCodeSample,
        };
    }

    /// <summary>Builds the attributes that fill the given fields.</summary>
    /// <param name="fields">The fields to fill.</param>
    /// <returns>The attributes by key.</returns>
    private static Dictionary<string, string> Fill(IEnumerable<PluginDomainField> fields)
    {
        return fields.ToDictionary(field => field.Key, ValueFor);
    }

    /// <summary>Runs the plugin's own check.</summary>
    /// <param name="domain">The domain.</param>
    /// <param name="holder">The kind of holder.</param>
    /// <param name="attributes">The attributes.</param>
    /// <returns>What the check found.</returns>
    private static RegRuAttributeCheck Check(string domain, PluginDomainHolder holder, Dictionary<string, string> attributes)
    {
        return RegRuExtendedAttributes.Check(RegRuDomainName.Parse(domain).Present(), Contact(holder), attributes);
    }

    /// <summary>The fields of every declared zone are the ones the plugin takes, for every operation.</summary>
    /// <param name="domain">The domain.</param>
    /// <param name="holder">The kind of holder.</param>
    [Theory]
    [MemberData(nameof(DeclaredCases))]
    public void Declared_FullSetAndRequiredSet_AreAcceptedByBoth(string domain, PluginDomainHolder holder)
    {
        foreach (var operation in Operations)
        {
            var fields = Declared(domain, holder, operation);
            fields.Should().NotBeEmpty($"{domain} is declared for {operation}");

            var full = Fill(fields);
            PluginDomainFieldRules.Validate(fields, full).Should().BeEmpty();
            Check(domain, holder, full).Should().Be(RegRuAttributeCheck.Accepted);

            var required = Fill(fields.Where(field => field.Required));
            PluginDomainFieldRules.Validate(fields, required).Should().BeEmpty();
            Check(domain, holder, required).Should().Be(RegRuAttributeCheck.Accepted);
        }
    }

    /// <summary>A required field that is missing or blank is refused by both.</summary>
    /// <param name="domain">The domain.</param>
    /// <param name="holder">The kind of holder.</param>
    [Theory]
    [MemberData(nameof(DeclaredCases))]
    public void Declared_AMissingOrBlankRequiredField_IsRefusedByBoth(string domain, PluginDomainHolder holder)
    {
        var fields = Declared(domain, holder, PluginDomainOperations.Register);

        foreach (var required in fields.Where(field => field.Required))
        {
            var missing = Fill(fields);
            missing.Remove(required.Key);
            var blank = Fill(fields);
            blank[required.Key] = " ";

            foreach (var attributes in new[] { missing, blank })
            {
                PluginDomainFieldRules.Validate(fields, attributes)
                    .Should().ContainSingle(violation => violation.Key == required.Key
                        && violation.Reason == PluginDomainFieldViolationReason.Required);
                Check(domain, holder, attributes).Should().Be(RegRuAttributeCheck.Incomplete);
            }
        }
    }

    /// <summary>An attribute that no field declares is refused by both, never dropped.</summary>
    /// <param name="domain">The domain.</param>
    /// <param name="holder">The kind of holder.</param>
    [Theory]
    [MemberData(nameof(DeclaredCases))]
    public void Declared_AnUnknownAttribute_IsRefusedByBoth(string domain, PluginDomainHolder holder)
    {
        var fields = Declared(domain, holder, PluginDomainOperations.Register);
        var attributes = Fill(fields);
        attributes["shoe-size"] = "42";

        PluginDomainFieldRules.Validate(fields, attributes)
            .Should().ContainSingle(violation => violation.Key == "shoe-size"
                && violation.Reason == PluginDomainFieldViolationReason.Unknown);
        Check(domain, holder, attributes).Should().Be(RegRuAttributeCheck.Unsupported);
    }

    /// <summary>
    /// Every attribute name the plugin knows is either declared for a zone and holder and taken there, or undeclared and
    /// refused there, so a field the plugin takes but the block lacks (or the other way round) fails here.
    /// </summary>
    /// <param name="domain">The domain.</param>
    /// <param name="holder">The kind of holder.</param>
    [Theory]
    [MemberData(nameof(DeclaredCases))]
    public void EveryAttributeNameOfThePlugin_IsTakenExactlyWhereItIsDeclared(string domain, PluginDomainHolder holder)
    {
        var fields = Declared(domain, holder, PluginDomainOperations.Register);
        var names = typeof(RegRuExtendedAttributes)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(member => member is { IsLiteral: true } && member.FieldType == typeof(string))
            .Select(member => (string)member.GetRawConstantValue().Present())
            .ToList();
        names.Should().NotBeEmpty();

        foreach (var name in names)
        {
            var attributes = new Dictionary<string, string> { [name] = "value" };
            var declared = fields.Any(field => field.Key == name);

            (Check(domain, holder, attributes) != RegRuAttributeCheck.Unsupported)
                .Should().Be(declared, $"{name} on {domain} must be declared exactly when the plugin takes it");
        }
    }

    /// <summary>
    /// The zones the block leaves out (the per-role zones <c>.сайт</c>, <c>.онлайн</c> and <c>.es</c>) ask the host for
    /// nothing, and the plugin still refuses an order for them that carries no attributes; an ordinary zone asks for
    /// nothing and is accepted.
    /// </summary>
    [Fact]
    public void UndeclaredZones_AskForNothing_AndThePluginKeepsRefusingThePerRoleOnes()
    {
        foreach (var domain in UndeclaredDomains)
        {
            foreach (var holder in new[] { PluginDomainHolder.Individual, PluginDomainHolder.Organization })
            {
                foreach (var operation in Operations)
                {
                    Declared(domain, holder, operation).Should().BeEmpty(domain);
                }

                Check(domain, holder, []).Should().Be(RegRuAttributeCheck.Incomplete, domain);
            }
        }

        Declared("example.com", PluginDomainHolder.Individual, PluginDomainOperations.Register).Should().BeEmpty();
        Check("example.com", PluginDomainHolder.Individual, []).Should().Be(RegRuAttributeCheck.Accepted);
    }

    /// <summary>A Russian zone asks a person and an organisation for different fields, and a person's date is a date field.</summary>
    [Fact]
    public void RussianZones_AskAPersonAndAnOrganisationForTheirOwnFields()
    {
        var person = Declared("example.ru", PluginDomainHolder.Individual, PluginDomainOperations.Register);
        var organisation = Declared("example.ru", PluginDomainHolder.Organization, PluginDomainOperations.Register);

        person.Select(field => field.Key).Should().Equal("person_r", "passport", "birth_date");
        person.Single(field => field.Key == "birth_date").Type.Should().Be(PluginDomainFieldType.Date);
        organisation.Where(field => field.Required).Select(field => field.Key)
            .Should().Equal("org_r", "code", "address_r", "address_r_city");
        organisation.Where(field => !field.Required).Select(field => field.Key).Should().Equal("kpp", "ogrn");
    }

    /// <summary>The tax code is 10 or 12 digits, and the birth date is the ISO date the SDK sends.</summary>
    [Fact]
    public void RussianValues_AreCheckedByThePatternAndTheDateFormat()
    {
        var person = Declared("example.ru", PluginDomainHolder.Individual, PluginDomainOperations.Register);
        var organisation = Declared("example.ru", PluginDomainHolder.Organization, PluginDomainOperations.Register);

        var badDate = Fill(person);
        badDate["birth_date"] = "07.11.1980";
        PluginDomainFieldRules.Validate(person, badDate).Should().ContainSingle()
            .Which.Reason.Should().Be(PluginDomainFieldViolationReason.Format);

        foreach (var code in new[] { "7701234567", "770123456789" })
        {
            var attributes = Fill(organisation);
            attributes["code"] = code;
            PluginDomainFieldRules.Validate(organisation, attributes).Should().BeEmpty(code);
        }

        foreach (var code in new[] { "770123456", "77012345678", "77012345ab" })
        {
            var attributes = Fill(organisation);
            attributes["code"] = code;
            PluginDomainFieldRules.Validate(organisation, attributes).Should().ContainSingle(code)
                .Which.Reason.Should().Be(PluginDomainFieldViolationReason.Pattern);
        }
    }

    /// <summary>Every operation the plugin checks the attributes in is declared for every set, so a host asks in all of them.</summary>
    [Fact]
    public void EverySet_IsDeclaredForRegisterTransferAndContactChange()
    {
        var manifest = ManifestReader.Read();

        manifest.DomainFields.Should().NotBeEmpty();
        manifest.DomainFields.Should().OnlyContain(set => set.Operations == PluginDomainOperations.All);
    }

    /// <summary>Every label, description and option of a field is a text key defined in every language, and no such key is left unused.</summary>
    [Fact]
    public void DomainFieldTexts_AreDefinedInEveryLanguage_AndAllUsed()
    {
        var manifest = ManifestReader.Read();
        var used = manifest.DomainFields
            .SelectMany(set => set.Fields)
            .SelectMany(field => new[] { field.Label, field.Description }.Concat(field.Options.Select(option => option.Label)))
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);

        foreach (var locale in new[] { "en", "ru", "hy" })
        {
            manifest.Locales[locale].Keys.Should().Contain(used, $"{locale} must word every domain field text");
            manifest.Locales[locale].Keys.Where(key => key.StartsWith("domain.", StringComparison.Ordinal))
                .Should().BeEquivalentTo(used, $"{locale} holds no domain text that no field uses");
        }
    }
}
