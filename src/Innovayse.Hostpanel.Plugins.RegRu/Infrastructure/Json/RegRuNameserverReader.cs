using System.Text.Json;
using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Json;

/// <summary>
/// Reads the answer to <c>domain/get_nss</c>: the nameservers of a domain, each with the addresses REG.RU lists for a
/// nameserver that lives under the domain. REG.RU writes the addresses as one text, a comma separated text or an array.
/// </summary>
internal static class RegRuNameserverReader
{
    /// <summary>Reads the nameservers of the one domain the answer names.</summary>
    /// <param name="answer">The answer of the call.</param>
    /// <returns>The nameservers in order, or the refusal of the item of the domain.</returns>
    /// <exception cref="RegRuUnexpectedReplyException">The answer holds no item, or a nameserver has no name.</exception>
    public static RegRuRead<IReadOnlyList<RegRuNameserverHost>> Read(JsonElement answer)
    {
        var item = RegRuItems.Single(answer, RegRuMembers.Domains);
        var outcome = RegRuItems.OutcomeOf(item);
        if (outcome != RegRuOutcome.Accepted)
        {
            return RegRuRead<IReadOnlyList<RegRuNameserverHost>>.Refused(outcome);
        }

        IReadOnlyList<RegRuNameserverHost> hosts =
        [
            .. RegRuJson.ReadArray(item, RegRuMembers.Nss).Select(ReadHost),
        ];
        return RegRuRead<IReadOnlyList<RegRuNameserverHost>>.Found(hosts);
    }

    /// <summary>Reads one nameserver.</summary>
    /// <param name="entry">The entry of the list.</param>
    /// <returns>The nameserver with its addresses.</returns>
    /// <exception cref="RegRuUnexpectedReplyException">The entry has no name.</exception>
    private static RegRuNameserverHost ReadHost(JsonElement entry)
    {
        var name = RegRuJson.ReadString(entry, RegRuMembers.Ns)?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(name))
        {
            throw new RegRuUnexpectedReplyException(RegRuUnexpectedKind.UnreadableAnswer);
        }

        return new RegRuNameserverHost(name, ReadAddresses(entry));
    }

    /// <summary>Reads the addresses of a nameserver.</summary>
    /// <param name="entry">The entry of the list.</param>
    /// <returns>The addresses, or an empty list for a nameserver with none.</returns>
    private static IReadOnlyList<string> ReadAddresses(JsonElement entry)
    {
        if (!RegRuJson.TryGet(entry, RegRuMembers.Ip, out var member))
        {
            return [];
        }

        List<JsonElement> elements = member.ValueKind == JsonValueKind.Array ? [.. member.EnumerateArray()] : [member];
        return
        [
            .. elements
                .Where(element => element.ValueKind == JsonValueKind.String)
                .SelectMany(element => (element.GetString() ?? string.Empty)
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                .Distinct(StringComparer.OrdinalIgnoreCase),
        ];
    }
}
