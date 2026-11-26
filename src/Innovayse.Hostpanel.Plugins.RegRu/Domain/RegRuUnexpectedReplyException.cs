using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.RegRu.Domain;

/// <summary>
/// An answer of REG.RU arrived but the plugin may not act on it: it is not the API, it is too long, it came from
/// another address, or it does not prove what the call needed. The plugin throws, because it does not know what
/// happened. The message is a fixed phrase for the kind, with the status number when there was one, and never repeats
/// anything REG.RU said.
/// </summary>
public sealed class RegRuUnexpectedReplyException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="RegRuUnexpectedReplyException"/> class.</summary>
    /// <param name="kind">Why the answer cannot be acted on.</param>
    /// <param name="status">The HTTP status, or <see langword="null"/> when it does not matter.</param>
    public RegRuUnexpectedReplyException(RegRuUnexpectedKind kind, int? status = null)
        : base(Describe(kind, status))
    {
        Kind = kind;
        Status = status;
    }

    /// <summary>Gets why the answer cannot be acted on.</summary>
    public RegRuUnexpectedKind Kind { get; }

    /// <summary>Gets the HTTP status, or <see langword="null"/> when it does not matter.</summary>
    public int? Status { get; }

    /// <summary>Writes the message.</summary>
    /// <param name="kind">Why the answer cannot be acted on.</param>
    /// <param name="status">The status, or <see langword="null"/>.</param>
    /// <returns>The phrase of the kind, followed by the status when there is one.</returns>
    private static string Describe(RegRuUnexpectedKind kind, int? status)
    {
        var phrase = kind switch
        {
            RegRuUnexpectedKind.NotApi => "REG.RU answered something that is not its API.",
            RegRuUnexpectedKind.TooLarge => "REG.RU answered more than the plugin reads.",
            RegRuUnexpectedKind.WrongHost => "The answer did not come from the address of the API.",
            RegRuUnexpectedKind.UnexpectedStatus => "REG.RU answered a status that settles nothing for this call.",
            RegRuUnexpectedKind.NoProofOfPurchase => "REG.RU did not confirm the purchase.",
            RegRuUnexpectedKind.UnreadableWhois => "REG.RU gave no usable dates for the domain.",
            RegRuUnexpectedKind.UnreadableZone =>
                "The DNS zone holds a record that could not be read, so it was not changed.",
            RegRuUnexpectedKind.UnreadableDnssec =>
                "The domain lists a DNSSEC record that could not be read, so the set is not complete.",
            RegRuUnexpectedKind.DnssecInProgress => "The DNSSEC keys of the domain are being changed.",
            RegRuUnexpectedKind.AccessRefused => "REG.RU refused the login or the password of the account.",
            RegRuUnexpectedKind.AddressNotAllowed => "REG.RU refused the address the call came from.",
            RegRuUnexpectedKind.SettingsNotApplied => "REG.RU did not take the switches that came with the order.",
            RegRuUnexpectedKind.UnreadableList => "The domain list of REG.RU holds an entry that could not be read.",
            RegRuUnexpectedKind.UnreadableAnswer => "The answer of REG.RU lacks a part the plugin needs.",
            RegRuUnexpectedKind.NotPermitted => "REG.RU does not let the account use this call.",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "The kind is not known."),
        };

        return status is { } code ? $"{phrase} HTTP {code}." : phrase;
    }
}
