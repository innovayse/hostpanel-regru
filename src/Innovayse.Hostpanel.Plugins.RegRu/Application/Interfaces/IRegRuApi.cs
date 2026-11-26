using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.RegRu.Application.Interfaces;

/// <summary>
/// The door to the REG.API 2 of REG.RU. Every call carries the login and the password of the account, so there is no
/// session. An answer that settles the matter (a refusal, a domain that is not held) is a typed value. An exception
/// means the outcome is not known: the request failed, REG.RU answered an error that settles nothing, the account or the
/// address was refused, or the answer was not the API of REG.RU. Every method can throw
/// <see cref="RegRuUnavailableException"/> and <see cref="RegRuUnexpectedReplyException"/>.
/// </summary>
public interface IRegRuApi
{
    /// <summary>Proves that REG.RU accepts the account, without reading or changing anything.</summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when REG.RU accepted the account.</returns>
    /// <exception cref="RegRuUnexpectedReplyException">
    /// The login or password (<see cref="RegRuUnexpectedKind.AccessRefused"/>) or the address
    /// (<see cref="RegRuUnexpectedKind.AddressNotAllowed"/>) was refused, or the answer is not the API.
    /// </exception>
    Task CheckAccountAsync(RegRuConnection connection, CancellationToken ct);

    /// <summary>Asks whether a domain name can be registered. Read only.</summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="domain">The name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>What REG.RU says about the name.</returns>
    Task<RegRuAvailability> CheckAvailabilityAsync(RegRuConnection connection, RegRuDomainName domain, CancellationToken ct);

    /// <summary>Looks a domain up in the account. Read only.</summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="domain">The name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The domain, or <see langword="null"/> when the account does not hold it.</returns>
    Task<RegRuDomain?> FindDomainAsync(RegRuConnection connection, RegRuDomainName domain, CancellationToken ct);

    /// <summary>Reads every domain of the account. Read only.</summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The domains, in the order REG.RU lists them.</returns>
    Task<IReadOnlyList<RegRuDomain>> ListDomainsAsync(RegRuConnection connection, CancellationToken ct);

    /// <summary>Reads where an incoming transfer stands. Read only.</summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="domain">The name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The state, or <see langword="null"/> when REG.RU knows no transfer of the name for the account.</returns>
    Task<RegRuTransferState?> GetTransferStateAsync(RegRuConnection connection, RegRuDomainName domain, CancellationToken ct);

    /// <summary>Orders a registration or an incoming transfer, paid from the prepaid balance of the account.</summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="purchase">The order.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How REG.RU answered.</returns>
    Task<RegRuOutcome> PurchaseAsync(RegRuConnection connection, RegRuPurchase purchase, CancellationToken ct);

    /// <summary>Renews a domain, paid from the prepaid balance of the account.</summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="domain">The name.</param>
    /// <param name="years">The term in years, at least 1.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How REG.RU answered.</returns>
    /// <exception cref="RegRuUnexpectedReplyException">
    /// REG.RU accepted the call but the answer does not say that the renewal was paid
    /// (<see cref="RegRuUnexpectedKind.NoProofOfPurchase"/>).
    /// </exception>
    Task<RegRuOutcome> RenewAsync(RegRuConnection connection, RegRuDomainName domain, int years, CancellationToken ct);

    /// <summary>Cancels an incoming transfer that has not completed.</summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="domain">The name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How REG.RU answered.</returns>
    Task<RegRuOutcome> CancelTransferAsync(RegRuConnection connection, RegRuDomainName domain, CancellationToken ct);

    /// <summary>
    /// Replaces the authorization code of an incoming transfer, which REG.RU takes only before it has asked the registry.
    /// </summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="domain">The name.</param>
    /// <param name="authCode">The new authorization code; a secret.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How REG.RU answered.</returns>
    Task<RegRuOutcome> SetTransferAuthCodeAsync(
        RegRuConnection connection,
        RegRuDomainName domain,
        string authCode,
        CancellationToken ct);

    /// <summary>Reads the nameservers of a domain with the addresses of the ones that live under the domain. Read only.</summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="domain">The name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The nameservers in order, not found when the account does not hold the domain, or another refusal.</returns>
    Task<RegRuRead<IReadOnlyList<RegRuNameserverHost>>> GetNameserversAsync(
        RegRuConnection connection,
        RegRuDomainName domain,
        CancellationToken ct);

    /// <summary>Replaces the nameservers of a domain.</summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="domain">The name.</param>
    /// <param name="nameservers">
    /// The complete list, in order. A nameserver that lives under the domain carries its addresses.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How REG.RU answered.</returns>
    Task<RegRuOutcome> SetNameserversAsync(
        RegRuConnection connection,
        RegRuDomainName domain,
        IReadOnlyList<RegRuNameserverHost> nameservers,
        CancellationToken ct);

    /// <summary>Registers a nameserver host under an international domain.</summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="domain">The domain the host lives under.</param>
    /// <param name="host">The name of the host.</param>
    /// <param name="addresses">The addresses of the host; at least one.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How REG.RU answered.</returns>
    /// <exception cref="RegRuUnexpectedReplyException">The answer does not say whether the registry took the host.</exception>
    Task<RegRuOutcome> RegisterNameserverAsync(
        RegRuConnection connection,
        RegRuDomainName domain,
        string host,
        IReadOnlyList<string> addresses,
        CancellationToken ct);

    /// <summary>Deletes a nameserver host, or one address of it, under an international domain.</summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="domain">The domain the host lives under.</param>
    /// <param name="host">The name of the host.</param>
    /// <param name="address">The address to delete, or <see langword="null"/> when none is known.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How REG.RU answered.</returns>
    /// <exception cref="RegRuUnexpectedReplyException">The answer does not say whether the registry took the change.</exception>
    Task<RegRuOutcome> DeleteNameserverAsync(
        RegRuConnection connection,
        RegRuDomainName domain,
        string host,
        string? address,
        CancellationToken ct);

    /// <summary>Switches the automatic renewal of a domain at REG.RU on or off.</summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="domain">The name.</param>
    /// <param name="enabled">The wanted state.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How REG.RU answered.</returns>
    Task<RegRuOutcome> SetAutoRenewAsync(RegRuConnection connection, RegRuDomainName domain, bool enabled, CancellationToken ct);

    /// <summary>Hides or shows the contact data of a person in the WHOIS record of a Russian zone.</summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="domain">The name.</param>
    /// <param name="enabled">The wanted state; <see langword="true"/> hides the data.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How REG.RU answered.</returns>
    Task<RegRuOutcome> SetWhoisPrivacyAsync(RegRuConnection connection, RegRuDomainName domain, bool enabled, CancellationToken ct);

    /// <summary>Replaces the contacts of a domain.</summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="change">The domain and the contacts.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How REG.RU answered.</returns>
    Task<RegRuOutcome> UpdateContactsAsync(RegRuConnection connection, RegRuContactChange change, CancellationToken ct);

    /// <summary>Reads the registrant contact of a domain. Read only.</summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="domain">The name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The contact, or <see langword="null"/> when the account does not hold the domain.</returns>
    Task<RegistrarContact?> GetContactAsync(RegRuConnection connection, RegRuDomainName domain, CancellationToken ct);

    /// <summary>Reads the DNS zone of a domain. Read only.</summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="domain">The name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The zone, not found when the account does not hold the domain, or another refusal, for example for a domain that
    /// does not use the nameservers of REG.RU.
    /// </returns>
    Task<RegRuRead<RegRuZone>> GetZoneAsync(RegRuConnection connection, RegRuDomainName domain, CancellationToken ct);

    /// <summary>Adds and removes records of the zone of a domain, in order, in one request.</summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="domain">The name.</param>
    /// <param name="changes">The steps, in the order they run.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How REG.RU answered.</returns>
    Task<RegRuOutcome> ChangeZoneAsync(
        RegRuConnection connection,
        RegRuDomainName domain,
        IReadOnlyList<RegRuZoneChange> changes,
        CancellationToken ct);

    /// <summary>Reads the DNSSEC delegation signer records of a domain. Read only.</summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="domain">The name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The records (an empty list when DNSSEC is off), not found when the account does not hold the domain, or another
    /// refusal.
    /// </returns>
    /// <exception cref="RegRuUnexpectedReplyException">
    /// A record cannot be read (<see cref="RegRuUnexpectedKind.UnreadableDnssec"/>) or the keys are being changed
    /// (<see cref="RegRuUnexpectedKind.DnssecInProgress"/>).
    /// </exception>
    Task<RegRuRead<IReadOnlyList<RegistrarDsRecord>>> GetDnssecAsync(
        RegRuConnection connection,
        RegRuDomainName domain,
        CancellationToken ct);

    /// <summary>Replaces the DNSSEC delegation signer records of a domain.</summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="domain">The name.</param>
    /// <param name="records">The complete set; an empty list turns DNSSEC off.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How REG.RU answered.</returns>
    Task<RegRuOutcome> SetDnssecAsync(
        RegRuConnection connection,
        RegRuDomainName domain,
        IReadOnlyList<RegistrarDsRecord> records,
        CancellationToken ct);

    /// <summary>Reads the price list of every zone. Read only.</summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The zones with a price the plugin can read, per year.</returns>
    Task<IReadOnlyList<RegRuTldPrice>> GetPricesAsync(RegRuConnection connection, CancellationToken ct);

    /// <summary>Asks REG.RU for names that match a search term. Read only.</summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="query">The search term.</param>
    /// <param name="zones">The zones to suggest, without a leading dot, or an empty list for the choice of REG.RU.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The proposed names with the zones they are free in.</returns>
    Task<IReadOnlyList<RegRuSuggestion>> GetSuggestionsAsync(
        RegRuConnection connection,
        string query,
        IReadOnlyList<string> zones,
        CancellationToken ct);

    /// <summary>Reads the prepaid balance of the account. Read only.</summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The balance.</returns>
    Task<RegRuBalance> GetBalanceAsync(RegRuConnection connection, CancellationToken ct);
}
