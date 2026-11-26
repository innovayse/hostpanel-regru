using System.Globalization;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.RegRu.Domain;

/// <summary>
/// The extended attributes of a contact that REG.RU takes. The zones of the Russian registry (<c>.ru</c>, <c>.su</c>,
/// <c>.рф</c>) want details the SDK contact has no member for: the name in Russian, the passport and the birth date of
/// a person, or the name in Russian and the tax code of an organisation. A few international zones want registry data
/// too: <c>.us</c> (the purpose and the category of the holder), <c>.pro</c> (the profession), <c>.lv</c> and
/// <c>.ro</c> (the registration number, the VAT number and the type of the holder), <c>.сайт</c> and <c>.онлайн</c> (the
/// Cyrillic name and address of each role), <c>.kz</c> (the address of the server and the purpose), <c>.jobs</c> (the
/// company and the job) and <c>.es</c> (the legal form and the identification of each role). The host carries them in
/// <see cref="RegistrarRegisterContext.ExtendedAttributes"/> under the names REG.RU gives them, and the plugin passes
/// them on. The same zones, holders and names are declared in the <c>domainFields</c> block of <c>plugin.json</c>, which
/// is how the host knows what to ask for; a test keeps the two in step. Every other zone takes none, and an attribute
/// that has no field is refused, never dropped: a domain registered without what the registry asked for is not what was
/// ordered.
/// </summary>
public static class RegRuExtendedAttributes
{
    /// <summary>The full name of a person in Russian.</summary>
    public const string PersonRussian = "person_r";

    /// <summary>The passport of a person, with the date and place of issue as REG.RU writes it.</summary>
    public const string Passport = "passport";

    /// <summary>The birth date of a person. The host sends <c>yyyy-MM-dd</c>, and REG.RU takes <c>DD.MM.YYYY</c>, see <see cref="ToWireValue"/>.</summary>
    public const string BirthDate = "birth_date";

    /// <summary>The name of an organisation in Russian.</summary>
    public const string OrganizationRussian = "org_r";

    /// <summary>The tax code (INN) of an organisation.</summary>
    public const string TaxCode = "code";

    /// <summary>The tax registration reason code (KPP) of an organisation.</summary>
    public const string RegistrationReason = "kpp";

    /// <summary>The state registration number (OGRN) of an organisation.</summary>
    public const string StateRegistration = "ogrn";

    /// <summary>The legal address of an organisation in Russian, which starts with its postal code.</summary>
    public const string LegalAddress = "address_r";

    /// <summary>The city of the legal address of an organisation, in Russian.</summary>
    public const string LegalAddressCity = "address_r_city";

    /// <summary>The purpose a <c>.us</c> domain is used for: <c>P1</c> to <c>P5</c>.</summary>
    public const string UsPurpose = "RselnexusAppPurpose";

    /// <summary>The category of the holder of a <c>.us</c> domain: <c>C11</c>, <c>C12</c>, <c>C21</c>, <c>C31</c> or <c>C32</c>.</summary>
    public const string UsCategory = "RselnexusCategory";

    /// <summary>The profession of the holder of a <c>.pro</c> domain.</summary>
    public const string Profession = "pro_profession";

    /// <summary>The unified registration number of the holder of a <c>.lv</c> or <c>.ro</c> domain.</summary>
    public const string RegistrationNumber = "idnumber";

    /// <summary>The VAT number of the holder of a <c>.lv</c> or <c>.ro</c> domain.</summary>
    public const string VatNumber = "vatid";

    /// <summary>The type of the holder of a <c>.lv</c> or <c>.ro</c> domain: <c>individual</c> or <c>organization</c>.</summary>
    public const string HolderType = "registrant_type";

    /// <summary>The region of the server of a <c>.kz</c> domain.</summary>
    public const string ServerRegion = "srvloc_state";

    /// <summary>The city of the server of a <c>.kz</c> domain.</summary>
    public const string ServerCity = "srvloc_city";

    /// <summary>The street address of the server of a <c>.kz</c> domain.</summary>
    public const string ServerStreet = "srvloc_street";

    /// <summary>The description of what a <c>.kz</c> domain is for.</summary>
    public const string RegistrationPurpose = "reg_purpose";

    /// <summary>The address of the website of the company of a <c>.jobs</c> domain.</summary>
    public const string CompanyUrl = "company_url";

    /// <summary>The industry code of the company of a <c>.jobs</c> domain.</summary>
    public const string IndustryClassification = "ind_classification";

    /// <summary>Whether the company of a <c>.jobs</c> domain is a member of the Human Resource Association: <c>yes</c> or <c>no</c>.</summary>
    public const string HumanResourceMember = "hra_name";

    /// <summary>The job title of the contact of a <c>.jobs</c> domain.</summary>
    public const string JobTitle = "job_title";

    /// <summary>Whether the contact of a <c>.jobs</c> domain is administrative: <c>0</c> or <c>1</c>.</summary>
    public const string AdministrativeContact = "admin_type";

    /// <summary>The format the host writes a date in, as the SDK declares it for a date field.</summary>
    private const string HostDateFormat = "yyyy-MM-dd";

    /// <summary>The format REG.RU takes a birth date in.</summary>
    private const string RegistryDateFormat = "dd.MM.yyyy";

    /// <summary>The prefixes of the four roles of an international zone: owner, administrator, technical and billing.</summary>
    private static readonly string[] RolePrefixes = ["o", "a", "t", "b"];

    /// <summary>The attributes of a person that must be present.</summary>
    private static readonly string[] PersonRequired = [PersonRussian, Passport, BirthDate];

    /// <summary>The attributes of an organisation that must be present.</summary>
    private static readonly string[] OrganizationRequired = [OrganizationRussian, TaxCode, LegalAddress, LegalAddressCity];

    /// <summary>The attributes of an organisation that may be present besides the required ones.</summary>
    private static readonly string[] OrganizationOptional = [RegistrationReason, StateRegistration];

    /// <summary>The suffixes of the Cyrillic fields of a role of a <c>.сайт</c> or <c>.онлайн</c> domain.</summary>
    private static readonly string[] CyrillicFields = ["first_name_r", "last_name_r", "company_r", "city_r", "addr_r"];

    /// <summary>The suffixes of the fields of a role of a <c>.es</c> domain.</summary>
    private static readonly string[] SpanishFields = ["es_form_juridica", "es_identificacion", "es_tipo_identificacion"];

    /// <summary>The rules of the international zones that take registry data, by the suffix after the first label.</summary>
    private static readonly IReadOnlyDictionary<string, RegRuZoneRule> ZoneRules = new Dictionary<string, RegRuZoneRule>(
        StringComparer.Ordinal)
    {
        ["us"] = new([UsPurpose, UsCategory], []),
        ["pro"] = new([Profession], []),
        ["lv"] = new([], [RegistrationNumber, VatNumber, HolderType]),
        ["ro"] = new([], [RegistrationNumber, VatNumber, HolderType]),
        ["xn--80aswg"] = new(PerRole(CyrillicFields), []),
        ["xn--80asehdb"] = new(PerRole(CyrillicFields), []),
        ["jobs"] = new([CompanyUrl, IndustryClassification, HumanResourceMember, JobTitle, AdministrativeContact], []),
        ["es"] = new(PerRole(SpanishFields), []),
    };

    /// <summary>The attributes of a <c>.kz</c> domain, which every zone of Kazakhstan shares.</summary>
    private static readonly RegRuZoneRule KazakhstanRule =
        new([ServerRegion, ServerCity, ServerStreet, RegistrationPurpose], []);

    /// <summary>
    /// Checks the extended attributes of a contact against the zone of the domain.
    /// </summary>
    /// <param name="domain">The domain the contact is for.</param>
    /// <param name="contact">The registrant contact; one with an organisation is an organisation, any other is a person.</param>
    /// <param name="attributes">The extended attributes the host sent.</param>
    /// <returns>Accepted, Unsupported when REG.RU has no field for an attribute, or Incomplete.</returns>
    public static RegRuAttributeCheck Check(
        RegRuDomainName domain,
        RegistrarContact contact,
        IReadOnlyDictionary<string, string> attributes)
    {
        var rule = RuleFor(domain, contact);
        if (rule is null)
        {
            return attributes.Count == 0 ? RegRuAttributeCheck.Accepted : RegRuAttributeCheck.Unsupported;
        }

        if (attributes.Keys.Any(key => !rule.Takes(key)))
        {
            return RegRuAttributeCheck.Unsupported;
        }

        return rule.IsCompleteIn(attributes) ? RegRuAttributeCheck.Accepted : RegRuAttributeCheck.Incomplete;
    }

    /// <summary>
    /// Turns the value of an attribute into the text REG.RU takes. A date field reaches the plugin as <c>yyyy-MM-dd</c>,
    /// and REG.RU wants the birth date as <c>DD.MM.YYYY</c>; every other value, and a birth date that is not in the
    /// host's format (one already written the way REG.RU takes it), goes on as it is, because REG.RU is the one that
    /// checks the value.
    /// </summary>
    /// <param name="name">The name of the attribute.</param>
    /// <param name="value">The value the host sent.</param>
    /// <returns>The value to send to REG.RU.</returns>
    public static string ToWireValue(string name, string value)
    {
        if (name == BirthDate
            && DateOnly.TryParseExact(value.Trim(), HostDateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return date.ToString(RegistryDateFormat, CultureInfo.InvariantCulture);
        }

        return value;
    }

    /// <summary>Tells whether the registrant is an organisation rather than a person.</summary>
    /// <param name="contact">The registrant contact.</param>
    /// <returns><see langword="true"/> when the contact names an organisation.</returns>
    public static bool IsOrganization(RegistrarContact contact)
    {
        return !string.IsNullOrWhiteSpace(contact.Organization);
    }

    /// <summary>Finds the attributes a zone takes.</summary>
    /// <param name="domain">The domain.</param>
    /// <param name="contact">The registrant contact, which decides between a person and an organisation.</param>
    /// <returns>The rule, or <see langword="null"/> for a zone that takes no attribute.</returns>
    private static RegRuZoneRule? RuleFor(RegRuDomainName domain, RegistrarContact contact)
    {
        if (domain.IsRussianZone)
        {
            return IsOrganization(contact)
                ? new RegRuZoneRule(OrganizationRequired, OrganizationOptional)
                : new RegRuZoneRule(PersonRequired, []);
        }

        if (domain.Tld == "kz" || domain.Tld.EndsWith(".kz", StringComparison.Ordinal))
        {
            return KazakhstanRule;
        }

        return ZoneRules.GetValueOrDefault(domain.Tld);
    }

    /// <summary>Names a field of every role of an international zone.</summary>
    /// <param name="suffixes">The suffixes of the fields of one role.</param>
    /// <returns>The names with the prefix of each role, for example <c>o_first_name_r</c>.</returns>
    private static string[] PerRole(string[] suffixes)
    {
        return [.. RolePrefixes.SelectMany(prefix => suffixes.Select(suffix => $"{prefix}_{suffix}"))];
    }
}
