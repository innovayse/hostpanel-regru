using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;
using Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Json;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Infrastructure;

/// <summary>
/// The table of the error codes of REG.RU: each code of the error list of the API reference is thrown, mapped to an
/// outcome or read as a state of a name, and the codes the plugin leaves to the default are named on purpose.
/// </summary>
public sealed class RegRuErrorsTests
{
    /// <summary>
    /// The codes of the reference the plugin leaves as a plain refusal (<see cref="RegRuOutcome.Declined"/>), because
    /// nothing a host can do differs between them: an order that is already there, a fault of the order or an account
    /// matter REG.RU explains in its own text.
    /// </summary>
    private static readonly string[] LeftDeclined =
    [
        "DOMAIN_ALREADY_ORDERED",
        "DOUBLE_ORDER",
        "ORDER_ALREADY_PAYED",
        "NOT_FOUND_UNIQUE_REQUIRED_DATA",
        "NO_CONTRACT",
        "INSTALMENT_NOT_ALLOWED_FOR_SU",
        "CANT_OBTAIN_EXPDATE",
        "BAD_USER_SERVID",
        "USER_SERVID_IS_NOT_UNIQUE",
        "SERVICE_NOT_SPECIFIED",
        "PARTCONTROL_GRANT_DISABLED",
        "SERVICE_ALREADY_EXISTS",
        "CLIENT_NOT_FOUND",
    ];

    /// <summary>Every code of the error list of the reference, so a code added to the table is checked against it.</summary>
    private static readonly string[] Documented =
    [
        "ONLY_POST_ALLOWED", "QUERY_PARAMS_DISALLOWED", "NO_USERNAME", "NO_AUTH", "PASSWORD_AUTH_FAILED",
        "RESELLER_AUTH_FAILED", "ACCESS_DENIED", "PURCHASES_DISABLED", "ACCESS_DENIED_FROM_IP", "ACCOUNT_BLOCKED",
        "USER_AUTHENTICATION_FAILED", "MORE_THAN_ONE_ACCOUNT_WITH_THE_SAME_EMAIL", "DOMAIN_NOT_FOUND",
        "SERVICE_NOT_FOUND", "SERVICE_NOT_SPECIFIED", "SERVICE_ID_NOT_FOUND", "NO_DOMAIN", "INVALID_DOMAIN_NAME_FORMAT",
        "INVALID_SERVICE_ID", "INVALID_DOMAIN_NAME_PUNYCODE", "BAD_USER_SERVID", "USER_SERVID_IS_NOT_UNIQUE",
        "TOO_MANY_OBJECTS_IN_ONE_REQUEST", "CLIENT_NOT_FOUND", "DOMAIN_PROTECTION", "NOT_ALLOWED_ORDER_BY_API",
        "PARTCONTROL_GRANT_DISABLED", "SERVICE_UNAVAILABLE", "BILLING_LOCK", "DOMAIN_BAD_NAME",
        "DOMAIN_BAD_NAME_ONLYDIGITS", "HAVE_MIXED_CODETABLES", "DOMAIN_BAD_TLD", "TLD_DISABLED", "DOMAIN_NAME_MUSTBEENG",
        "DOMAIN_NAME_MUSTBERUS", "DOMAIN_ALREADY_EXISTS", "DOMAIN_INVALID_LENGTH", "DOMAIN_STOP_LIST",
        "DOMAIN_STOP_PATTERN", "FREE_DATE_IN_FUTURE", "NO_CONTRACT", "INVALID_PUNYCODE_INPUT", "CONNECTION_FAILED",
        "DOMAIN_ALREADY_ORDERED", "DOMAIN_EXPIRED", "DOMAIN_TOO_YOUNG", "CANT_OBTAIN_EXPDATE",
        "DOMAIN_CLIENT_TRANSFER_PROHIBITED", "DOMAIN_TRANSFER_PROHIBITED_UNKNOWN", "DOMAIN_REGISTERED_VIA_DIRECTI",
        "NOT_FOUND_UNIQUE_REQUIRED_DATA", "ORDER_ALREADY_PAYED", "DOUBLE_ORDER", "DOMAIN_ORDER_LOCKED",
        "INSTALMENT_NOT_ALLOWED_FOR_SU", "UNAVAILABLE_DOMAIN_ZONE", "DOMAIN_IS_NOT_USE_REGRU_NSS",
        "REVERSE_ZONE_API_NOT_SUPPORTED", "IP_INVALID", "SUBD_INVALID", "CONFLICT_CNAME", "UNSUPPORTED_UNICODE_SYMBOL",
        "DOMAIN_DOESNT_SUPPORT_DNSSEC", "CANT_GET_INFO_FROM_REGISTRY", "DNSSEC_UPDATING_IN_PROGRESS",
        "DOMAIN_USES_REGRU_NSS", "INVALID_RECORDS", "NO_SUCH_COMMAND", "HTTPS_ONLY", "PARAMETER_MISSING",
        "PARAMETER_INCORRECT", "NOT_ENOUGH_MONEY", "INTERNAL_ERROR", "SERVICE_OPERATIONS_DISABLED",
        "UNSUPPORTED_CURRENCY", "PRICES_NOT_FOUND", "SERVICE_ALREADY_EXISTS", "DOMAIN_IS_NOT_ACTIVE",
        "DOMAIN_IS_NOT_VERIFIED", "AUTHINFO_NOT_FOUND", "INVALID_AUTHINFO", "PERSON_IS_NOT_COUNTRY_RESIDENT", "WAITING",
        "NOT_A_TRANSFER_ORDER", "INVALID_NSS", "UNDELEGATION_NOT_SUPPORTED_BY_TLD",
        "UNDELEGATION_NOT_SUPPORTED_BY_DOMAIN_STATE", "ESIA_IDENTIFICATION_REQUIRED", "INCORRECT_STATE", "PROLONG_ERROR",
        "SERVICE_NOT_SUSPENDED", "SERVICE_EXPIRED", "INVALID_ACTION",
    ];

    /// <summary>The codes that say the login is wrong, the address is not allowed or the account may not use the call.</summary>
    /// <param name="code">The error code.</param>
    /// <param name="kind">What the thrown exception says.</param>
    [Theory]
    [InlineData("PASSWORD_AUTH_FAILED", RegRuUnexpectedKind.AccessRefused)]
    [InlineData("NO_USERNAME", RegRuUnexpectedKind.AccessRefused)]
    [InlineData("NO_AUTH", RegRuUnexpectedKind.AccessRefused)]
    [InlineData("USER_AUTHENTICATION_FAILED", RegRuUnexpectedKind.AccessRefused)]
    [InlineData("MORE_THAN_ONE_ACCOUNT_WITH_THE_SAME_EMAIL", RegRuUnexpectedKind.AccessRefused)]
    [InlineData("ACCESS_DENIED_FROM_IP", RegRuUnexpectedKind.AddressNotAllowed)]
    [InlineData("ACCESS_DENIED", RegRuUnexpectedKind.NotPermitted)]
    [InlineData("ACCOUNT_BLOCKED", RegRuUnexpectedKind.NotPermitted)]
    [InlineData("PURCHASES_DISABLED", RegRuUnexpectedKind.NotPermitted)]
    [InlineData("RESELLER_AUTH_FAILED", RegRuUnexpectedKind.NotPermitted)]
    [InlineData("ESIA_IDENTIFICATION_REQUIRED", RegRuUnexpectedKind.NotPermitted)]
    [InlineData("NO_SUCH_COMMAND", RegRuUnexpectedKind.UnexpectedStatus)]
    [InlineData("HTTPS_ONLY", RegRuUnexpectedKind.UnexpectedStatus)]
    [InlineData("ONLY_POST_ALLOWED", RegRuUnexpectedKind.UnexpectedStatus)]
    [InlineData("QUERY_PARAMS_DISALLOWED", RegRuUnexpectedKind.UnexpectedStatus)]
    public void ThrowIfNotSettled_ThrowsForAnAccountOrRouteProblem(string code, RegRuUnexpectedKind kind)
    {
        var act = () => RegRuErrors.ThrowIfNotSettled(code);

        act.Should().ThrowExactly<RegRuUnexpectedReplyException>().Which.Kind.Should().Be(kind);
    }

    /// <summary>The codes that say REG.RU limits the calls or failed, which leave the result of the call unknown.</summary>
    /// <param name="code">The error code.</param>
    /// <param name="kind">What the thrown exception says.</param>
    [Theory]
    [InlineData("IP_EXCEEDED_ALLOWED_CONNECTION_RATE", RegRuUnavailableKind.RateLimited)]
    [InlineData("ACCOUNT_EXCEEDED_ALLOWED_CONNECTION_RATE", RegRuUnavailableKind.RateLimited)]
    [InlineData("BILLING_LOCK", RegRuUnavailableKind.RateLimited)]
    [InlineData("INTERNAL_API_ERROR", RegRuUnavailableKind.ServerError)]
    [InlineData("INTERNAL_ERROR", RegRuUnavailableKind.ServerError)]
    [InlineData("SERVICE_UNAVAILABLE", RegRuUnavailableKind.ServerError)]
    [InlineData("CONNECTION_FAILED", RegRuUnavailableKind.ServerError)]
    [InlineData("CANT_GET_INFO_FROM_REGISTRY", RegRuUnavailableKind.ServerError)]
    [InlineData("DOMAIN_ORDER_LOCKED", RegRuUnavailableKind.ServerError)]
    [InlineData("DNSSEC_UPDATING_IN_PROGRESS", RegRuUnavailableKind.ServerError)]
    public void ThrowIfNotSettled_ThrowsForALimitOrAFailure(string code, RegRuUnavailableKind kind)
    {
        var act = () => RegRuErrors.ThrowIfNotSettled(code);

        act.Should().ThrowExactly<RegRuUnavailableException>().Which.Kind.Should().Be(kind);
    }

    /// <summary>A code that settles what happened, and no code at all, throw nothing.</summary>
    /// <param name="code">The error code, or none.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("DOMAIN_NOT_FOUND")]
    [InlineData("NOT_ENOUGH_MONEY")]
    [InlineData("A_CODE_NOBODY_KNOWS")]
    public void ThrowIfNotSettled_ForASettledCode_ThrowsNothing(string? code)
    {
        var act = () => RegRuErrors.ThrowIfNotSettled(code);

        act.Should().NotThrow();
    }

    /// <summary>Each code that settles what happened is an outcome.</summary>
    /// <param name="code">The error code.</param>
    /// <param name="outcome">The outcome.</param>
    [Theory]
    [InlineData("DOMAIN_NOT_FOUND", RegRuOutcome.NotFound)]
    [InlineData("SERVICE_NOT_FOUND", RegRuOutcome.NotFound)]
    [InlineData("SERVICE_ID_NOT_FOUND", RegRuOutcome.NotFound)]
    [InlineData("DOMAIN_ALREADY_EXISTS", RegRuOutcome.DomainUnavailable)]
    [InlineData("DOMAIN_BAD_NAME", RegRuOutcome.DomainUnavailable)]
    [InlineData("DOMAIN_BAD_NAME_ONLYDIGITS", RegRuOutcome.DomainUnavailable)]
    [InlineData("DOMAIN_STOP_LIST", RegRuOutcome.DomainUnavailable)]
    [InlineData("DOMAIN_STOP_PATTERN", RegRuOutcome.DomainUnavailable)]
    [InlineData("FREE_DATE_IN_FUTURE", RegRuOutcome.DomainUnavailable)]
    [InlineData("DOMAIN_INVALID_LENGTH", RegRuOutcome.DomainUnavailable)]
    [InlineData("HAVE_MIXED_CODETABLES", RegRuOutcome.DomainUnavailable)]
    [InlineData("DOMAIN_NAME_MUSTBEENG", RegRuOutcome.DomainUnavailable)]
    [InlineData("DOMAIN_NAME_MUSTBERUS", RegRuOutcome.DomainUnavailable)]
    [InlineData("INVALID_DOMAIN_NAME_PUNYCODE", RegRuOutcome.DomainUnavailable)]
    [InlineData("INVALID_PUNYCODE_INPUT", RegRuOutcome.DomainUnavailable)]
    [InlineData("INVALID_DOMAIN_NAME", RegRuOutcome.InvalidName)]
    [InlineData("INVALID_DOMAIN_NAME_FORMAT", RegRuOutcome.InvalidName)]
    [InlineData("NO_DOMAIN", RegRuOutcome.InvalidName)]
    [InlineData("DOMAIN_BAD_TLD", RegRuOutcome.TldNotOffered)]
    [InlineData("TLD_DISABLED", RegRuOutcome.TldNotOffered)]
    [InlineData("UNAVAILABLE_DOMAIN_ZONE", RegRuOutcome.TldNotOffered)]
    [InlineData("INVALID_CONTACTS", RegRuOutcome.ContactInvalid)]
    [InlineData("PERSON_IS_NOT_COUNTRY_RESIDENT", RegRuOutcome.ContactInvalid)]
    [InlineData("CONTACTS_NOT_FOUND", RegRuOutcome.ContactInvalid)]
    [InlineData("NOT_ENOUGH_MONEY", RegRuOutcome.InsufficientFunds)]
    [InlineData("AUTHINFO_NOT_FOUND", RegRuOutcome.AuthCodeInvalid)]
    [InlineData("INVALID_AUTHINFO", RegRuOutcome.AuthCodeInvalid)]
    [InlineData("DOMAIN_PROTECTION", RegRuOutcome.NotPermitted)]
    [InlineData("NOT_ALLOWED_ORDER_BY_API", RegRuOutcome.NotPermitted)]
    [InlineData("SERVICE_OPERATIONS_DISABLED", RegRuOutcome.NotPermitted)]
    [InlineData("DOMAIN_IS_NOT_VERIFIED", RegRuOutcome.NotPermitted)]
    [InlineData("PARAMETER_INCORRECT", RegRuOutcome.Rejected)]
    [InlineData("PARAMETER_MISSING", RegRuOutcome.Rejected)]
    [InlineData("IP_INVALID", RegRuOutcome.Rejected)]
    [InlineData("SUBD_INVALID", RegRuOutcome.Rejected)]
    [InlineData("CONFLICT_CNAME", RegRuOutcome.Rejected)]
    [InlineData("INVALID_RECORDS", RegRuOutcome.Rejected)]
    [InlineData("INVALID_ACTION", RegRuOutcome.Rejected)]
    [InlineData("INVALID_NSS", RegRuOutcome.NameserversInvalid)]
    [InlineData("DOMAIN_USES_REGRU_NSS", RegRuOutcome.UsesRegRuNameservers)]
    [InlineData("DOMAIN_TOO_YOUNG", RegRuOutcome.NotAllowed)]
    [InlineData("DOMAIN_CLIENT_TRANSFER_PROHIBITED", RegRuOutcome.NotAllowed)]
    [InlineData("DOMAIN_TRANSFER_PROHIBITED_UNKNOWN", RegRuOutcome.NotAllowed)]
    [InlineData("DOMAIN_REGISTERED_VIA_DIRECTI", RegRuOutcome.NotAllowed)]
    [InlineData("DOMAIN_EXPIRED", RegRuOutcome.NotAllowed)]
    [InlineData("INCORRECT_STATE", RegRuOutcome.NotAllowed)]
    [InlineData("PROLONG_ERROR", RegRuOutcome.NotAllowed)]
    [InlineData("DOMAIN_IS_NOT_ACTIVE", RegRuOutcome.NotAllowed)]
    [InlineData("DOMAIN_IS_NOT_USE_REGRU_NSS", RegRuOutcome.NotAllowed)]
    [InlineData("DOMAIN_DOESNT_SUPPORT_DNSSEC", RegRuOutcome.NotAllowed)]
    [InlineData("UNDELEGATION_NOT_SUPPORTED_BY_TLD", RegRuOutcome.NotAllowed)]
    [InlineData("UNDELEGATION_NOT_SUPPORTED_BY_DOMAIN_STATE", RegRuOutcome.NotAllowed)]
    [InlineData("A_CODE_NOBODY_KNOWS", RegRuOutcome.Declined)]
    [InlineData(null, RegRuOutcome.Declined)]
    public void OutcomeFor_MapsTheCode(string? code, RegRuOutcome outcome)
    {
        RegRuErrors.OutcomeFor(code).Should().Be(outcome);
    }

    /// <summary>The code of an availability check says whether the name is taken, reserved, invalid or of a zone not sold.</summary>
    /// <param name="code">The error code.</param>
    /// <param name="state">The state of the name.</param>
    [Theory]
    [InlineData("DOMAIN_ALREADY_EXISTS", RegRuAvailabilityState.Registered)]
    [InlineData("DOMAIN_BAD_NAME", RegRuAvailabilityState.Reserved)]
    [InlineData("DOMAIN_STOP_LIST", RegRuAvailabilityState.Reserved)]
    [InlineData("DOMAIN_STOP_PATTERN", RegRuAvailabilityState.Reserved)]
    [InlineData("FREE_DATE_IN_FUTURE", RegRuAvailabilityState.Reserved)]
    [InlineData("DOMAIN_BAD_TLD", RegRuAvailabilityState.TldNotSupported)]
    [InlineData("TLD_DISABLED", RegRuAvailabilityState.TldNotSupported)]
    [InlineData("UNAVAILABLE_DOMAIN_ZONE", RegRuAvailabilityState.TldNotSupported)]
    [InlineData("INVALID_DOMAIN_NAME", RegRuAvailabilityState.InvalidName)]
    [InlineData("INVALID_DOMAIN_NAME_FORMAT", RegRuAvailabilityState.InvalidName)]
    [InlineData("INVALID_DOMAIN_NAME_PUNYCODE", RegRuAvailabilityState.InvalidName)]
    [InlineData("INVALID_PUNYCODE_INPUT", RegRuAvailabilityState.InvalidName)]
    [InlineData("NO_DOMAIN", RegRuAvailabilityState.InvalidName)]
    [InlineData("DOMAIN_INVALID_LENGTH", RegRuAvailabilityState.InvalidName)]
    [InlineData("DOMAIN_BAD_NAME_ONLYDIGITS", RegRuAvailabilityState.InvalidName)]
    [InlineData("HAVE_MIXED_CODETABLES", RegRuAvailabilityState.InvalidName)]
    [InlineData("DOMAIN_NAME_MUSTBEENG", RegRuAvailabilityState.InvalidName)]
    [InlineData("DOMAIN_NAME_MUSTBERUS", RegRuAvailabilityState.InvalidName)]
    [InlineData("DOMAIN_ALREADY_ORDERED", RegRuAvailabilityState.Unavailable)]
    [InlineData("A_CODE_NOBODY_KNOWS", RegRuAvailabilityState.Unavailable)]
    public void AvailabilityFor_ReadsTheStateOfTheName(string code, RegRuAvailabilityState state)
    {
        RegRuErrors.AvailabilityFor(code).Should().Be(state);
    }

    /// <summary>A failure of the check itself says nothing about the name, so it is thrown and not read as a state.</summary>
    [Fact]
    public void AvailabilityFor_ForAFailureOfTheCheck_Throws()
    {
        var act = () => RegRuErrors.AvailabilityFor("CONNECTION_FAILED");

        act.Should().ThrowExactly<RegRuUnavailableException>();
    }

    /// <summary>
    /// Every code of the reference is handled on purpose: it is thrown, it is an outcome the plugin names, or it is in
    /// the short list left to the default, so a code that slips through the table fails here.
    /// </summary>
    [Fact]
    public void EveryDocumentedCode_IsThrownMappedOrLeftToTheDefaultOnPurpose()
    {
        var unhandled = Documented.Distinct().Where(code => !IsHandled(code)).ToList();

        unhandled.Should().BeEmpty();
    }

    /// <summary>Tells whether the table does something with a code.</summary>
    /// <param name="code">The error code.</param>
    /// <returns><see langword="true"/> when the code is thrown, mapped or left declined on purpose.</returns>
    private static bool IsHandled(string code)
    {
        try
        {
            RegRuErrors.ThrowIfNotSettled(code);
        }
        catch (Exception ex) when (ex is RegRuUnexpectedReplyException or RegRuUnavailableException)
        {
            return true;
        }

        return RegRuErrors.OutcomeFor(code) != RegRuOutcome.Declined || LeftDeclined.Contains(code);
    }
}
