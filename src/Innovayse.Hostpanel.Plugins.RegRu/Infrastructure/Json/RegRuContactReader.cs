using System.Text.Json;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;
using Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Json;

/// <summary>
/// Reads the registrant of a domain from the details REG.RU gives for a service. A domain of an international zone shows
/// the contacts as the fields of its registrant (<c>o_first_name</c> and the others) and a domain of a Russian zone shows
/// a person or an organisation, so both shapes map to the one contact of the SDK. A detail that is absent is empty, never
/// invented.
/// </summary>
internal static class RegRuContactReader
{
    /// <summary>Reads the answer to <c>service/get_details</c> for one domain.</summary>
    /// <param name="answer">The answer of the call.</param>
    /// <returns>The contact, or <see langword="null"/> when the account does not hold the domain.</returns>
    /// <exception cref="RegRuUnexpectedReplyException">The details have neither shape of a registrant.</exception>
    public static RegistrarContact? Read(JsonElement answer)
    {
        var item = RegRuItems.Single(answer, RegRuMembers.Services);
        var outcome = RegRuItems.OutcomeOf(item);
        if (outcome == RegRuOutcome.NotFound)
        {
            return null;
        }

        if (outcome != RegRuOutcome.Accepted || !RegRuJson.TryGet(item, RegRuMembers.Details, out var details))
        {
            throw new RegRuUnexpectedReplyException(RegRuUnexpectedKind.UnreadableAnswer);
        }

        if (RegRuJson.ReadString(details, RegRuMembers.FirstName) is not null
            || RegRuJson.ReadString(details, RegRuMembers.LastName) is not null)
        {
            return ReadInternational(details);
        }

        if (RegRuJson.ReadString(details, RegRuMembers.Person) is not null
            || RegRuJson.ReadString(details, RegRuMembers.Organization) is not null)
        {
            return ReadRussian(details);
        }

        throw new RegRuUnexpectedReplyException(RegRuUnexpectedKind.UnreadableAnswer);
    }

    /// <summary>Reads the registrant of a domain of an international zone.</summary>
    /// <param name="details">The details of the service.</param>
    /// <returns>The contact. The company the plugin writes for a person is not an organisation, so it reads as none.</returns>
    private static RegistrarContact ReadInternational(JsonElement details)
    {
        var company = RegRuJson.ReadString(details, RegRuMembers.Company);
        return new RegistrarContact(
            Text(details, RegRuMembers.FirstName),
            Text(details, RegRuMembers.LastName),
            string.IsNullOrWhiteSpace(company) || company == RegRuContactMapper.PrivatePersonCompany ? null : company,
            Text(details, RegRuMembers.Email),
            Text(details, RegRuMembers.Phone),
            Text(details, RegRuMembers.Address),
            null,
            Text(details, RegRuMembers.City),
            Text(details, RegRuMembers.Region),
            Text(details, RegRuMembers.Postcode),
            Text(details, RegRuMembers.CountryCode));
    }

    /// <summary>Reads the holder of a domain of a Russian zone.</summary>
    /// <param name="details">The details of the service.</param>
    /// <returns>
    /// The contact: a person is split into the first and the last word of the name, an organisation keeps its name.
    /// </returns>
    private static RegistrarContact ReadRussian(JsonElement details)
    {
        var organization = RegRuJson.ReadString(details, RegRuMembers.Organization);
        var words = Text(details, RegRuMembers.Person).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return new RegistrarContact(
            words.Length > 0 ? words[0] : string.Empty,
            words.Length > 1 ? words[^1] : string.Empty,
            string.IsNullOrWhiteSpace(organization) ? null : organization,
            Text(details, RegRuMembers.RussianEmail),
            Text(details, RegRuMembers.RussianPhone),
            Text(details, RegRuMembers.PostalAddress),
            null,
            Text(details, RegRuMembers.PostalCity),
            string.Empty,
            string.Empty,
            Text(details, RegRuMembers.Country));
    }

    /// <summary>Reads a text of the details, empty when it is absent.</summary>
    /// <param name="details">The details of the service.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The text, or an empty text.</returns>
    private static string Text(JsonElement details, string name)
    {
        return RegRuJson.ReadString(details, name) ?? string.Empty;
    }
}
