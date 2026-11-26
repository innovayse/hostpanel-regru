using System.Globalization;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Json;

/// <summary>
/// Reads the answers about DNSSEC: the status of a domain and its delegation signer records. A record that cannot be read
/// stops the read, because a set with a record left out would read as DNSSEC being off.
/// </summary>
internal static class RegRuDnssecReader
{
    /// <summary>The part of a delegation signer line that follows the owner name and the class.</summary>
    private const string DsType = "DS";

    /// <summary>The numbers a delegation signer record states before its digest: key tag, algorithm, digest type.</summary>
    private const int NumbersBeforeDigest = 3;

    /// <summary>Reads the answer to <c>dnssec/get_status</c> for one domain.</summary>
    /// <param name="answer">The answer of the call.</param>
    /// <returns>The outcome of the item and, when it worked, its status word.</returns>
    public static (RegRuOutcome Outcome, string? Status) ReadStatus(JsonElement answer)
    {
        var item = RegRuItems.Single(answer, RegRuMembers.Domains);
        var outcome = RegRuItems.OutcomeOf(item);
        return outcome == RegRuOutcome.Accepted
            ? (outcome, RegRuJson.ReadString(item, RegRuMembers.Status))
            : (outcome, null);
    }

    /// <summary>Reads the answer to <c>dnssec/get_records</c> for one domain.</summary>
    /// <param name="answer">The answer of the call.</param>
    /// <returns>The records, or the outcome that says why REG.RU gave none.</returns>
    /// <exception cref="RegRuUnexpectedReplyException">A record holds no delegation signer line that can be read.</exception>
    public static RegRuRead<IReadOnlyList<RegistrarDsRecord>> ReadRecords(JsonElement answer)
    {
        var item = RegRuItems.Single(answer, RegRuMembers.Domains);
        var outcome = RegRuItems.OutcomeOf(item);
        if (outcome != RegRuOutcome.Accepted)
        {
            return RegRuRead<IReadOnlyList<RegistrarDsRecord>>.Refused(outcome);
        }

        IReadOnlyList<RegistrarDsRecord> records =
        [
            .. RegRuJson.ReadArray(item, RegRuMembers.Records).Select(ReadRecord),
        ];
        return RegRuRead<IReadOnlyList<RegistrarDsRecord>>.Found(records);
    }

    /// <summary>Writes a delegation signer record as the line REG.RU takes for a key it passes to the parent zone.</summary>
    /// <param name="domain">The domain the record belongs to.</param>
    /// <param name="record">The record.</param>
    /// <returns>The line, for example <c>example.com. IN DS 12345 13 2 ABCDEF</c>.</returns>
    public static string Write(RegRuDomainName domain, RegistrarDsRecord record)
    {
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{domain.Full}. IN {DsType} {record.KeyTag} {record.Algorithm} {record.DigestType} {record.Digest}");
    }

    /// <summary>Reads a delegation signer line.</summary>
    /// <param name="text">The line; the digest may be split into groups by spaces.</param>
    /// <param name="record">The record, when the line can be read.</param>
    /// <returns><see langword="true"/> when the line holds the three numbers and a hexadecimal digest.</returns>
    public static bool TryParse(string text, out RegistrarDsRecord record)
    {
        record = new RegistrarDsRecord(0, 0, 0, string.Empty);
        var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var start = Array.FindIndex(parts, part => string.Equals(part, DsType, StringComparison.OrdinalIgnoreCase));
        if (start < 0 || parts.Length < start + NumbersBeforeDigest + 2)
        {
            return false;
        }

        var numbers = new int[NumbersBeforeDigest];
        for (var index = 0; index < NumbersBeforeDigest; index++)
        {
            var read = int.TryParse(
                parts[start + 1 + index],
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out numbers[index]);
            if (!read)
            {
                return false;
            }
        }

        var digest = string.Concat(parts[(start + 1 + NumbersBeforeDigest)..]);
        if (numbers[0] > ushort.MaxValue || !digest.All(Uri.IsHexDigit))
        {
            return false;
        }

        record = new RegistrarDsRecord(numbers[0], numbers[1], numbers[2], digest.ToUpperInvariant());
        return true;
    }

    /// <summary>Reads one DNSSEC record of a domain: its delegation signer line.</summary>
    /// <param name="entry">The record, which holds the lines by their type.</param>
    /// <returns>The delegation signer record.</returns>
    /// <exception cref="RegRuUnexpectedReplyException">The record has no delegation signer line that can be read.</exception>
    private static RegistrarDsRecord ReadRecord(JsonElement entry)
    {
        var line = RegRuJson.ReadString(entry, RegRuMembers.Ds);
        if (line is null || !TryParse(line, out var record))
        {
            throw new RegRuUnexpectedReplyException(RegRuUnexpectedKind.UnreadableDnssec);
        }

        return record;
    }
}
