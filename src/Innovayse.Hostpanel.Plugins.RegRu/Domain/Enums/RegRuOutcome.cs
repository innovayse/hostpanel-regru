namespace Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;

/// <summary>
/// How REG.RU answered a call that buys or changes something, as the error code of the answer says it. Only answers
/// that settle what happened are outcomes: a failure whose result is not known (a timeout, a rate limit, an internal
/// error, a refused account) is an exception instead. The values start at 1 and 0 is not valid.
/// </summary>
public enum RegRuOutcome
{
    /// <summary>REG.RU did what was asked.</summary>
    Accepted = 1,

    /// <summary>The account holds no such domain or service.</summary>
    NotFound = 2,

    /// <summary>The name is taken, reserved or not offered.</summary>
    DomainUnavailable = 3,

    /// <summary>REG.RU does not accept the name, or does not sell its zone.</summary>
    InvalidName = 4,

    /// <summary>REG.RU turned the contacts down.</summary>
    ContactInvalid = 5,

    /// <summary>REG.RU turned a parameter of the call down.</summary>
    Rejected = 6,

    /// <summary>The domain uses the nameservers of REG.RU, which the change does not allow.</summary>
    UsesRegRuNameservers = 7,

    /// <summary>REG.RU does not accept the nameservers: one does not exist, or the list is missing.</summary>
    NameserversInvalid = 10,

    /// <summary>The state of the domain does not allow the change.</summary>
    NotAllowed = 8,

    /// <summary>REG.RU turned the request down for a reason none of the other values names.</summary>
    Declined = 9,

    /// <summary>The prepaid balance of the account is too small for the order (<c>NOT_ENOUGH_MONEY</c>).</summary>
    InsufficientFunds = 11,

    /// <summary>The authorization code of a transfer is missing at REG.RU or has characters it does not accept.</summary>
    AuthCodeInvalid = 12,

    /// <summary>
    /// The account is known but may not do this to the domain: the domain is protected, the service cannot be ordered
    /// by the API or the operation is switched off for it.
    /// </summary>
    NotPermitted = 13,

    /// <summary>REG.RU does not sell the zone of the name.</summary>
    TldNotOffered = 14,
}
