using Hostpanel.Sdk.Plugins.Registrar;

namespace Innovayse.Hostpanel.Plugins.RegRu.Domain;

/// <summary>
/// The one rule for where WHOIS privacy exists at REG.RU: the call that hides contact data in WHOIS is the private person
/// flag of the Russian zones (<c>.ru</c>, <c>.su</c>, <c>.рф</c>), and it applies to a person, not to an organisation.
/// The international zones have no such switch in the API.
/// </summary>
public static class RegRuWhoisPrivacy
{
    /// <summary>Tells whether WHOIS privacy can be set on a domain.</summary>
    /// <param name="domain">The domain.</param>
    /// <param name="registrant">The registrant contact; an organisation cannot hide its data.</param>
    /// <returns><see langword="true"/> for a person who holds a domain of a Russian zone.</returns>
    public static bool IsOfferedFor(RegRuDomainName domain, RegistrarContact registrant)
    {
        return domain.IsRussianZone && !RegRuExtendedAttributes.IsOrganization(registrant);
    }

    /// <summary>Tells whether WHOIS privacy exists for a domain at all, whoever holds it.</summary>
    /// <param name="domain">The domain.</param>
    /// <returns><see langword="true"/> for a domain of a Russian zone.</returns>
    public static bool ExistsFor(RegRuDomainName domain)
    {
        return domain.IsRussianZone;
    }
}
