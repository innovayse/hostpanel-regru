using System.Net;
using System.Net.Sockets;

namespace Innovayse.Hostpanel.Plugins.RegRu.Domain;

/// <summary>
/// What REG.RU takes of a nameserver host that lives under the domain it serves (a glue record), checked once for every
/// operation that sends one. REG.RU registers such hosts for international zones only: the registry of the Russian
/// zones keeps them through the contacts of the domain, which the API does not offer.
/// </summary>
public static class RegRuChildNameservers
{
    /// <summary>Tells whether the zone of a domain takes nameserver hosts through the API.</summary>
    /// <param name="domain">The domain.</param>
    /// <returns><see langword="true"/> for an international zone.</returns>
    public static bool AreOfferedFor(RegRuDomainName domain)
    {
        return !domain.IsRussianZone;
    }

    /// <summary>Normalizes the name of a nameserver host and checks that it lives under the domain.</summary>
    /// <param name="domain">The domain the host belongs to.</param>
    /// <param name="host">The name the host sent; may be absent or malformed.</param>
    /// <returns>
    /// The name in lower case and ASCII, or <see langword="null"/> when it is not a valid name or is not a name under the
    /// domain, which would be a nameserver of another domain.
    /// </returns>
    public static string? NormalizeHost(RegRuDomainName domain, string? host)
    {
        var normalized = RegRuDomainName.Normalize(host);
        return normalized is not null && normalized.EndsWith($".{domain.Full}", StringComparison.Ordinal)
            ? normalized
            : null;
    }

    /// <summary>Normalizes the addresses of a nameserver host.</summary>
    /// <param name="addresses">The addresses the host sent.</param>
    /// <returns>
    /// The addresses in their canonical text, without repeats and in order, or <see langword="null"/> when the list is
    /// empty or an entry is not an IPv4 or IPv6 address.
    /// </returns>
    public static IReadOnlyList<string>? NormalizeAddresses(IReadOnlyList<string> addresses)
    {
        if (addresses.Count == 0)
        {
            return null;
        }

        List<string> normalized = [];
        foreach (var text in addresses)
        {
            if (!IPAddress.TryParse(text.Trim(), out var address)
                || address.AddressFamily is not (AddressFamily.InterNetwork or AddressFamily.InterNetworkV6))
            {
                return null;
            }

            normalized.Add(address.ToString());
        }

        return [.. normalized.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
    }

    /// <summary>Tells whether two lists hold the same addresses, in any order.</summary>
    /// <param name="listed">The addresses REG.RU lists.</param>
    /// <param name="wanted">The normalized addresses the host asks for.</param>
    /// <returns><see langword="true"/> when nothing would change.</returns>
    public static bool SameAddresses(IReadOnlyList<string> listed, IReadOnlyList<string> wanted)
    {
        var current = NormalizeAddresses(listed);
        return current is not null && current.SequenceEqual(wanted, StringComparer.Ordinal);
    }
}
