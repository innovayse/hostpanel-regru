using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.RegRu.Domain;

namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Wire;

/// <summary>
/// The one place the contacts of the SDK are turned into the fields REG.RU takes. A domain of an international zone takes
/// four roles, each as a block of fields with the prefix <c>o_</c> (owner), <c>a_</c> (administrator), <c>t_</c>
/// (technical) and <c>b_</c> (billing). A domain of a Russian zone takes one holder, a person or an organisation. A field
/// with no value is left out, so REG.RU names what is missing instead of storing an empty text.
/// </summary>
internal static class RegRuContactMapper
{
    /// <summary>
    /// The company REG.RU documents for a person who registers an international domain: its zones require a company, and
    /// its own examples give <c>Private Person</c> for an individual.
    /// </summary>
    public const string PrivatePersonCompany = "Private Person";

    /// <summary>The prefixes of the four roles of an international zone, in the order owner, administrator, technical, billing.</summary>
    private static readonly string[] RolePrefixes = ["o", "a", "t", "b"];

    /// <summary>Builds the contacts for a domain, in the shape its zone takes.</summary>
    /// <param name="domain">The domain.</param>
    /// <param name="registrant">The registrant contact.</param>
    /// <param name="roles">The contacts of the other roles; a role without one takes the registrant.</param>
    /// <param name="attributes">The extended attributes of the zone: the Russian details or the registry data.</param>
    /// <returns>The contacts by the field names REG.RU gives them.</returns>
    public static Dictionary<string, string> ToFields(
        RegRuDomainName domain,
        RegistrarContact registrant,
        RegistrarRoleContacts roles,
        IReadOnlyDictionary<string, string> attributes)
    {
        return domain.IsRussianZone ? ToRussian(registrant, attributes) : ToInternational(registrant, roles, attributes);
    }

    /// <summary>Builds the four role blocks of an international zone, with the registry data its zone asks for.</summary>
    /// <param name="registrant">The registrant contact.</param>
    /// <param name="roles">The contacts of the other roles; a role without one takes the registrant.</param>
    /// <param name="attributes">The registry data of the zone, already checked against it; empty for most zones.</param>
    /// <returns>The fields of the four blocks and of the registry data.</returns>
    private static Dictionary<string, string> ToInternational(
        RegistrarContact registrant,
        RegistrarRoleContacts roles,
        IReadOnlyDictionary<string, string> attributes)
    {
        RegistrarContact[] contacts =
        [
            registrant,
            roles.AdminOr(registrant),
            roles.TechnicalOr(registrant),
            roles.BillingOr(registrant),
        ];
        var fields = new Dictionary<string, string>();
        for (var index = 0; index < RolePrefixes.Length; index++)
        {
            AddRole(fields, RolePrefixes[index], contacts[index]);
        }

        AddAttributes(fields, attributes);

        return fields;
    }

    /// <summary>Builds the block of one role of an international zone.</summary>
    /// <param name="fields">The fields so far.</param>
    /// <param name="prefix">The prefix of the role.</param>
    /// <param name="contact">The contact of the role.</param>
    private static void AddRole(Dictionary<string, string> fields, string prefix, RegistrarContact contact)
    {
        Put(fields, $"{prefix}_company", contact.Organization ?? PrivatePersonCompany);
        Put(fields, $"{prefix}_first_name", contact.FirstName);
        Put(fields, $"{prefix}_last_name", contact.LastName);
        Put(fields, $"{prefix}_email", contact.Email);
        Put(fields, $"{prefix}_phone", contact.Phone);
        Put(fields, $"{prefix}_addr", Street(contact));
        Put(fields, $"{prefix}_city", contact.City);
        Put(fields, $"{prefix}_state", contact.State);
        Put(fields, $"{prefix}_postcode", contact.PostalCode);
        Put(fields, $"{prefix}_country_code", contact.Country);
    }

    /// <summary>Builds the holder of a Russian zone.</summary>
    /// <param name="registrant">The registrant contact; one with an organisation is an organisation.</param>
    /// <param name="attributes">The attributes REG.RU asks of a person or an organisation of a Russian zone.</param>
    /// <returns>The fields of the holder.</returns>
    private static Dictionary<string, string> ToRussian(
        RegistrarContact registrant,
        IReadOnlyDictionary<string, string> attributes)
    {
        var fields = new Dictionary<string, string>();
        if (RegRuExtendedAttributes.IsOrganization(registrant))
        {
            Put(fields, "org", registrant.Organization);
        }
        else
        {
            Put(fields, "person", $"{registrant.FirstName} {registrant.LastName}");
        }

        Put(fields, "p_addr", $"{registrant.PostalCode}, {registrant.City}, {Street(registrant)}");
        Put(fields, "p_addr_city", registrant.City);
        Put(fields, "phone", registrant.Phone);
        Put(fields, "e_mail", registrant.Email);
        Put(fields, "country", registrant.Country);
        AddAttributes(fields, attributes);

        return fields;
    }

    /// <summary>Adds the extended attributes the host sent, each in the text REG.RU takes.</summary>
    /// <param name="fields">The fields so far.</param>
    /// <param name="attributes">The attributes, already checked against the zone.</param>
    private static void AddAttributes(Dictionary<string, string> fields, IReadOnlyDictionary<string, string> attributes)
    {
        foreach (var (name, value) in attributes)
        {
            Put(fields, name, RegRuExtendedAttributes.ToWireValue(name, value));
        }
    }

    /// <summary>Joins the street address of a contact: its first line, then the second when there is one.</summary>
    /// <param name="contact">The contact.</param>
    /// <returns>The street address.</returns>
    private static string Street(RegistrarContact contact)
    {
        return string.IsNullOrWhiteSpace(contact.Address2)
            ? contact.Address1
            : $"{contact.Address1}, {contact.Address2}";
    }

    /// <summary>Sets a field unless its value is blank.</summary>
    /// <param name="fields">The fields so far.</param>
    /// <param name="name">The field name.</param>
    /// <param name="value">The value, which may be blank or absent.</param>
    private static void Put(Dictionary<string, string> fields, string name, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            fields[name] = value.Trim();
        }
    }
}
