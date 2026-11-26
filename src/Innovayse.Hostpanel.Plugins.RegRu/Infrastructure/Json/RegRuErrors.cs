using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Json;

/// <summary>
/// The one table of the error codes of REG.RU the plugin acts on: every code of the error list of the API reference, in
/// three groups. A code that leaves the result of the call unknown or says the call was wrong throws
/// (<see cref="ThrowIfNotSettled"/>), a code that settles what happened is an outcome
/// (<see cref="OutcomeFor"/>), and a code of an availability check is a state of the name
/// (<see cref="AvailabilityFor"/>). The code is the only thing read: the text that comes with it is translated by REG.RU
/// and can carry a domain or a contact detail, so it is never read, returned or logged. A code that is not in the table
/// is a refusal the plugin does not name, which an operation answers as <see cref="RegRuOutcome.Declined"/>.
/// </summary>
internal static class RegRuErrors
{
    /// <summary>The login or the password is wrong.</summary>
    public const string PasswordAuthFailed = "PASSWORD_AUTH_FAILED";

    /// <summary>The address the call came from is not in the API settings of the account.</summary>
    public const string AccessDeniedFromIp = "ACCESS_DENIED_FROM_IP";

    /// <summary>More than 1200 calls an hour came from one address.</summary>
    public const string IpRateExceeded = "IP_EXCEEDED_ALLOWED_CONNECTION_RATE";

    /// <summary>More than 1200 calls an hour were made with one account.</summary>
    public const string AccountRateExceeded = "ACCOUNT_EXCEEDED_ALLOWED_CONNECTION_RATE";

    /// <summary>REG.RU failed inside; whether the call took effect is not known.</summary>
    public const string InternalError = "INTERNAL_API_ERROR";

    /// <summary>The function is not one REG.RU has, which means a wrong route.</summary>
    public const string NoSuchCommand = "NO_SUCH_COMMAND";

    /// <summary>The codes that say the login is missing or wrong.</summary>
    private static readonly HashSet<string> LoginRefused = new(StringComparer.Ordinal)
    {
        PasswordAuthFailed,
        "NO_USERNAME",
        "NO_AUTH",
        "USER_AUTHENTICATION_FAILED",
        "MORE_THAN_ONE_ACCOUNT_WITH_THE_SAME_EMAIL",
    };

    /// <summary>The codes that say the account is known but may not use the call.</summary>
    private static readonly HashSet<string> AccountNotPermitted = new(StringComparer.Ordinal)
    {
        "ACCESS_DENIED",
        "ACCOUNT_BLOCKED",
        "PURCHASES_DISABLED",
        "RESELLER_AUTH_FAILED",
        "ESIA_IDENTIFICATION_REQUIRED",
    };

    /// <summary>The codes that say REG.RU limits how many calls run at once or in an hour.</summary>
    private static readonly HashSet<string> RateLimited = new(StringComparer.Ordinal)
    {
        IpRateExceeded,
        AccountRateExceeded,
        "BILLING_LOCK",
    };

    /// <summary>The codes that say REG.RU or the registry failed or is busy, so the call may be tried again.</summary>
    private static readonly HashSet<string> ServerFailed = new(StringComparer.Ordinal)
    {
        InternalError,
        "INTERNAL_ERROR",
        "SERVICE_UNAVAILABLE",
        "CONNECTION_FAILED",
        "CANT_GET_INFO_FROM_REGISTRY",
        "DOMAIN_ORDER_LOCKED",
        "DNSSEC_UPDATING_IN_PROGRESS",
    };

    /// <summary>The codes that say the request was not made the way the API takes it, which is a fault of the plugin.</summary>
    private static readonly HashSet<string> WrongRequest = new(StringComparer.Ordinal)
    {
        NoSuchCommand,
        "HTTPS_ONLY",
        "ONLY_POST_ALLOWED",
        "QUERY_PARAMS_DISALLOWED",
    };

    /// <summary>The codes of a name that breaks the naming rules of its zone, as the availability check reports them.</summary>
    private static readonly HashSet<string> NameRules = new(StringComparer.Ordinal)
    {
        "INVALID_DOMAIN_NAME",
        "INVALID_DOMAIN_NAME_FORMAT",
        "INVALID_DOMAIN_NAME_PUNYCODE",
        "INVALID_PUNYCODE_INPUT",
        "NO_DOMAIN",
        "DOMAIN_INVALID_LENGTH",
        "DOMAIN_BAD_NAME_ONLYDIGITS",
        "HAVE_MIXED_CODETABLES",
        "DOMAIN_NAME_MUSTBEENG",
        "DOMAIN_NAME_MUSTBERUS",
    };

    /// <summary>The codes that say the registry reserves the name or keeps it on a stop list.</summary>
    private static readonly HashSet<string> NameReserved = new(StringComparer.Ordinal)
    {
        "DOMAIN_BAD_NAME",
        "DOMAIN_STOP_LIST",
        "DOMAIN_STOP_PATTERN",
        "FREE_DATE_IN_FUTURE",
    };

    /// <summary>The codes that say REG.RU does not sell the zone of the name.</summary>
    private static readonly HashSet<string> ZoneNotOffered = new(StringComparer.Ordinal)
    {
        "DOMAIN_BAD_TLD",
        "TLD_DISABLED",
        "UNAVAILABLE_DOMAIN_ZONE",
    };

    /// <summary>
    /// Throws for a failure whose result is not known, or that is not about the request: a refused login or address, an
    /// account that may not use the call, a rate limit, a failure of REG.RU or of the registry, and a wrong route.
    /// </summary>
    /// <param name="code">The error code, of a whole call or of one item of a batch.</param>
    /// <exception cref="RegRuUnexpectedReplyException">The login, the address or the account was refused, or the route is wrong.</exception>
    /// <exception cref="RegRuUnavailableException">REG.RU limited the rate or failed.</exception>
    public static void ThrowIfNotSettled(string? code)
    {
        if (code is null)
        {
            return;
        }

        if (code == AccessDeniedFromIp)
        {
            throw new RegRuUnexpectedReplyException(RegRuUnexpectedKind.AddressNotAllowed);
        }

        if (LoginRefused.Contains(code))
        {
            throw new RegRuUnexpectedReplyException(RegRuUnexpectedKind.AccessRefused);
        }

        if (AccountNotPermitted.Contains(code))
        {
            throw new RegRuUnexpectedReplyException(RegRuUnexpectedKind.NotPermitted);
        }

        if (RateLimited.Contains(code))
        {
            throw new RegRuUnavailableException(RegRuUnavailableKind.RateLimited);
        }

        if (ServerFailed.Contains(code))
        {
            throw new RegRuUnavailableException(RegRuUnavailableKind.ServerError);
        }

        if (WrongRequest.Contains(code))
        {
            throw new RegRuUnexpectedReplyException(RegRuUnexpectedKind.UnexpectedStatus);
        }
    }

    /// <summary>Maps the code of an item of a batch, or of a call that settles what happened, to an outcome.</summary>
    /// <param name="code">The error code, or <see langword="null"/> or empty for an item that has none.</param>
    /// <returns>The outcome of the code; a code the plugin does not know is <see cref="RegRuOutcome.Declined"/>.</returns>
    public static RegRuOutcome OutcomeFor(string? code)
    {
        if (code is not null && ZoneNotOffered.Contains(code))
        {
            return RegRuOutcome.TldNotOffered;
        }

        return code switch
        {
            "DOMAIN_NOT_FOUND" or "SERVICE_NOT_FOUND" or "SERVICE_ID_NOT_FOUND" => RegRuOutcome.NotFound,
            "DOMAIN_ALREADY_EXISTS" => RegRuOutcome.DomainUnavailable,
            "INVALID_DOMAIN_NAME" or "INVALID_DOMAIN_NAME_FORMAT" or "NO_DOMAIN" => RegRuOutcome.InvalidName,
            "DOMAIN_BAD_NAME" or "DOMAIN_STOP_LIST" or "DOMAIN_STOP_PATTERN" or "FREE_DATE_IN_FUTURE"
                or "INVALID_DOMAIN_NAME_PUNYCODE" or "INVALID_PUNYCODE_INPUT" or "DOMAIN_INVALID_LENGTH"
                or "DOMAIN_BAD_NAME_ONLYDIGITS" or "HAVE_MIXED_CODETABLES" or "DOMAIN_NAME_MUSTBEENG"
                or "DOMAIN_NAME_MUSTBERUS" => RegRuOutcome.DomainUnavailable,
            "INVALID_CONTACTS" or "CONTACTS_NOT_FOUND" or "PERSON_IS_NOT_COUNTRY_RESIDENT" => RegRuOutcome.ContactInvalid,
            "NOT_ENOUGH_MONEY" => RegRuOutcome.InsufficientFunds,
            "AUTHINFO_NOT_FOUND" or "INVALID_AUTHINFO" => RegRuOutcome.AuthCodeInvalid,
            "DOMAIN_PROTECTION" or "NOT_ALLOWED_ORDER_BY_API" or "SERVICE_OPERATIONS_DISABLED"
                or "DOMAIN_IS_NOT_VERIFIED" => RegRuOutcome.NotPermitted,
            "PARAMETER_INCORRECT" or "PARAMETER_MISSING" or "INVALID_ZONE_RECORD_TYPE" or "INVALID_ACTION"
                or "INVALID_SERVICE_ID" or "TOO_MANY_OBJECTS_IN_ONE_REQUEST" or "UNSUPPORTED_CURRENCY"
                or "PRICES_NOT_FOUND" or "IP_INVALID" or "SUBD_INVALID" or "CONFLICT_CNAME" or "INVALID_RECORDS"
                or "UNSUPPORTED_UNICODE_SYMBOL" or "REVERSE_ZONE_API_NOT_SUPPORTED" => RegRuOutcome.Rejected,
            "INVALID_NSS" => RegRuOutcome.NameserversInvalid,
            "DOMAIN_USES_REGRU_NSS" => RegRuOutcome.UsesRegRuNameservers,
            "NOT_TRANSFERED_DOMAIN_STATUS" or "DATA_IS_READ_ONLY" or "DOMAIN_TOO_YOUNG"
                or "DOMAIN_CLIENT_TRANSFER_PROHIBITED" or "DOMAIN_TRANSFER_PROHIBITED_UNKNOWN"
                or "DOMAIN_REGISTERED_VIA_DIRECTI" or "DOMAIN_EXPIRED" or "INCORRECT_STATE" or "PROLONG_ERROR"
                or "DOMAIN_IS_NOT_ACTIVE" or "DOMAIN_IS_NOT_USE_REGRU_NSS" or "DOMAIN_DOESNT_SUPPORT_DNSSEC"
                or "UNDELEGATION_NOT_SUPPORTED_BY_TLD" or "UNDELEGATION_NOT_SUPPORTED_BY_DOMAIN_STATE"
                or "SERVICE_NOT_SUSPENDED" or "SERVICE_EXPIRED" or "NOT_A_TRANSFER_ORDER" or "WAITING"
                => RegRuOutcome.NotAllowed,
            _ => RegRuOutcome.Declined,
        };
    }

    /// <summary>Tells what the code of an availability check says about the name.</summary>
    /// <param name="code">The error code of the item of the name.</param>
    /// <returns>The state of the name; a code the plugin does not know says the name is unavailable.</returns>
    /// <exception cref="RegRuUnexpectedReplyException">The login, the address or the account was refused.</exception>
    /// <exception cref="RegRuUnavailableException">REG.RU or the registry failed, so nothing is known about the name.</exception>
    public static RegRuAvailabilityState AvailabilityFor(string code)
    {
        ThrowIfNotSettled(code);
        if (code == "DOMAIN_ALREADY_EXISTS")
        {
            return RegRuAvailabilityState.Registered;
        }

        if (NameReserved.Contains(code))
        {
            return RegRuAvailabilityState.Reserved;
        }

        if (ZoneNotOffered.Contains(code))
        {
            return RegRuAvailabilityState.TldNotSupported;
        }

        return NameRules.Contains(code) ? RegRuAvailabilityState.InvalidName : RegRuAvailabilityState.Unavailable;
    }
}
