namespace Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;

/// <summary>
/// Why an answer of REG.RU is not one the plugin may act on, although it arrived. The values start at 1 and 0 is not
/// valid.
/// </summary>
public enum RegRuUnexpectedKind
{
    /// <summary>The body is not the JSON envelope the API documents.</summary>
    NotApi = 1,

    /// <summary>The answer is longer than the plugin reads.</summary>
    TooLarge = 2,

    /// <summary>The answer did not come from the host, scheme and port of the API address.</summary>
    WrongHost = 3,

    /// <summary>The HTTP status settles nothing for this call: a wrong route or a status the plugin does not know.</summary>
    UnexpectedStatus = 4,

    /// <summary>The answer to a purchase does not prove that it was made.</summary>
    NoProofOfPurchase = 5,

    /// <summary>The domain is listed without the dates a WHOIS record needs.</summary>
    UnreadableWhois = 6,

    /// <summary>The zone holds a record that cannot be read, so a change would not know what it replaces.</summary>
    UnreadableZone = 7,

    /// <summary>The domain lists a DNSSEC record that cannot be read, so the set is not complete.</summary>
    UnreadableDnssec = 8,

    /// <summary>The DNSSEC keys of the domain are being changed, so the set read now is not final.</summary>
    DnssecInProgress = 9,

    /// <summary>REG.RU refused the credential of the account on a call (wrong login or password).</summary>
    AccessRefused = 10,

    /// <summary>REG.RU refused the address the call came from, which is not in the API settings of the account.</summary>
    AddressNotAllowed = 11,

    /// <summary>
    /// A domain was bought or is held, but REG.RU did not take the switches the order asked for, so the order is not
    /// known to be complete and the host repeats it.
    /// </summary>
    SettingsNotApplied = 12,

    /// <summary>The list of domains holds an entry with no usable name.</summary>
    UnreadableList = 13,

    /// <summary>The answer to a read lacks a part the read cannot do without.</summary>
    UnreadableAnswer = 14,

    /// <summary>
    /// REG.RU knows the account but does not let it use this call: the account or its API access is blocked, purchases are
    /// switched off, the call is for partners only, or the holder must be identified first.
    /// </summary>
    NotPermitted = 15,
}
