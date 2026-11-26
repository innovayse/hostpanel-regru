using System.Globalization;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Json;

/// <summary>
/// Reads the answers about the DNS zone of a domain: the records with the time to live of the zone, and the result of a
/// change. A record of a type the plugin offers that cannot be read stops the read, because a change decided without it
/// could add what is already there.
/// </summary>
internal static class RegRuZoneReader
{
    /// <summary>The record types the plugin reads; any other is skipped.</summary>
    private static readonly string[] KnownTypes =
    [
        RegRuRecordTypes.A,
        RegRuRecordTypes.Aaaa,
        RegRuRecordTypes.Cname,
        RegRuRecordTypes.Mx,
        RegRuRecordTypes.Txt,
        RegRuRecordTypes.Ns,
        RegRuRecordTypes.Srv,
        RegRuRecordTypes.Caa,
    ];

    /// <summary>Reads the answer to <c>zone/get_resource_records</c> for one domain.</summary>
    /// <param name="answer">The answer of the call.</param>
    /// <returns>The zone, or the outcome that says why REG.RU gave none.</returns>
    /// <exception cref="RegRuUnexpectedReplyException">A record of a type the plugin offers cannot be read.</exception>
    public static RegRuRead<RegRuZone> Read(JsonElement answer)
    {
        var item = RegRuItems.Single(answer, RegRuMembers.Domains);
        var outcome = RegRuItems.OutcomeOf(item);
        if (outcome != RegRuOutcome.Accepted)
        {
            return RegRuRead<RegRuZone>.Refused(outcome);
        }

        var records = RegRuJson.ReadArray(item, RegRuMembers.Rrs)
            .Where(record => IsKnownType(RegRuJson.ReadString(record, RegRuMembers.Rectype)))
            .Select(ReadRecord)
            .ToList();
        var ttl = RegRuJson.TryGet(item, RegRuMembers.Soa, out var soa)
            ? Seconds(RegRuJson.ReadString(soa, RegRuMembers.Ttl))
            : 0;
        return RegRuRead<RegRuZone>.Found(new RegRuZone(records, ttl));
    }

    /// <summary>
    /// Reads the answer to <c>zone/update_records</c> for one domain. The change worked only when the domain and every
    /// step of it did; the first step that failed names the outcome.
    /// </summary>
    /// <param name="answer">The answer of the call.</param>
    /// <returns>Accepted, or the outcome of the first failure.</returns>
    public static RegRuOutcome ReadChange(JsonElement answer)
    {
        var item = RegRuItems.Single(answer, RegRuMembers.Domains);
        var outcome = RegRuItems.OutcomeOf(item);
        if (outcome != RegRuOutcome.Accepted)
        {
            return outcome;
        }

        foreach (var step in RegRuJson.ReadArray(item, RegRuMembers.ActionList))
        {
            var stepOutcome = RegRuItems.OutcomeOf(step);
            if (stepOutcome != RegRuOutcome.Accepted)
            {
                return stepOutcome;
            }
        }

        return RegRuOutcome.Accepted;
    }

    /// <summary>
    /// Reads a time to live as REG.RU writes it: a number of seconds, or a number with the suffix <c>h</c> (hours),
    /// <c>d</c> (days) or <c>w</c> (weeks).
    /// </summary>
    /// <param name="text">The text of the zone, for example <c>1d</c> or <c>12h</c>; may be absent.</param>
    /// <returns>The seconds, or zero when the text is absent or in a form the plugin does not read.</returns>
    public static int Seconds(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return 0;
        }

        var trimmed = text.Trim();
        var factor = char.ToLowerInvariant(trimmed[^1]) switch
        {
            'h' => 3600,
            'd' => 86400,
            'w' => 604800,
            _ => 1,
        };
        var digits = factor == 1 ? trimmed : trimmed[..^1];
        var read = int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var count);
        return read && count <= int.MaxValue / factor ? count * factor : 0;
    }

    /// <summary>Tells whether a record type is one the plugin offers.</summary>
    /// <param name="type">The type as REG.RU spells it; may be absent.</param>
    /// <returns><see langword="true"/> for a type of the list.</returns>
    private static bool IsKnownType(string? type)
    {
        return type is not null && KnownTypes.Contains(type, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Reads one record of a type the plugin offers.</summary>
    /// <param name="record">The record.</param>
    /// <returns>The record.</returns>
    /// <exception cref="RegRuUnexpectedReplyException">The record has no content, or no priority for a type that has one.</exception>
    private static RegRuZoneRecord ReadRecord(JsonElement record)
    {
        var type = (RegRuJson.ReadString(record, RegRuMembers.Rectype) ?? string.Empty).ToUpperInvariant();
        var content = RegRuJson.ReadString(record, RegRuMembers.Content);
        var priority = RegRuJson.ReadInt(record, RegRuMembers.Prio);
        if (string.IsNullOrWhiteSpace(content) || (RegRuRecordTypes.HasPriority(type) && priority is null))
        {
            throw new RegRuUnexpectedReplyException(RegRuUnexpectedKind.UnreadableZone);
        }

        var host = RegRuJson.ReadString(record, RegRuMembers.Subname);
        return new RegRuZoneRecord(
            type,
            string.IsNullOrWhiteSpace(host) ? RegRuZoneRecord.ApexHost : host,
            content,
            RegRuRecordTypes.HasPriority(type) ? priority : null);
    }
}
