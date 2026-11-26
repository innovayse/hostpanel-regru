using System.Text.Json;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.RegRu.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;
using Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Json;
using Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Wire;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure;

/// <summary>
/// The door to REG.API 2 over the host's transport. Every call carries the login and the password, so there is no
/// session to open and no token to keep. A failure that settles what happened is an outcome; a failure whose result is
/// not known is an exception.
/// </summary>
/// <remarks>
/// Logs carry the name of the function and the status number only: addresses, bodies, accounts and domains are never
/// written.
/// </remarks>
internal sealed class RegRuApiClient : IRegRuApi
{
    /// <summary>The value of the parameter that adds the renewal prices to the price list.</summary>
    private const int WithRenewalPrices = 1;

    /// <summary>The service type that lists the domains of the account.</summary>
    private const string DomainServiceType = "domain";

    /// <summary>Sends the requests over the transport of the host.</summary>
    private readonly RegRuHttp _http;

    /// <summary>Structured logger.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="RegRuApiClient"/> class.</summary>
    /// <param name="http">Sends the requests over the transport of the host.</param>
    /// <param name="logger">Structured logger.</param>
    public RegRuApiClient(RegRuHttp http, ILogger logger)
    {
        _http = http;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task CheckAccountAsync(RegRuConnection connection, CancellationToken ct)
    {
        using var envelope = await CallAsync(connection, RegRuEndpoints.Nop, null, ct);
        RequireSuccess(envelope);
    }

    /// <inheritdoc/>
    public async Task<RegRuAvailability> CheckAvailabilityAsync(
        RegRuConnection connection,
        RegRuDomainName domain,
        CancellationToken ct)
    {
        using var envelope = await CallAsync(
            connection,
            RegRuEndpoints.DomainCheck,
            RegRuJson.Write(RegRuWireMapper.ToDomains(domain)),
            ct);
        return RegRuDomainReader.ReadAvailability(RequireSuccess(envelope), domain);
    }

    /// <inheritdoc/>
    public async Task<RegRuDomain?> FindDomainAsync(RegRuConnection connection, RegRuDomainName domain, CancellationToken ct)
    {
        using var envelope = await CallAsync(
            connection,
            RegRuEndpoints.ServiceInfo,
            RegRuJson.Write(RegRuWireMapper.ToDomains(domain)),
            ct);
        return IsAbsent(envelope) ? null : RegRuDomainReader.ReadHeld(RequireSuccess(envelope));
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<RegRuDomain>> ListDomainsAsync(RegRuConnection connection, CancellationToken ct)
    {
        using var envelope = await CallAsync(
            connection,
            RegRuEndpoints.ServiceList,
            RegRuJson.Write(new RegRuListWire(DomainServiceType)),
            ct);
        return RegRuDomainReader.ReadList(RequireSuccess(envelope));
    }

    /// <inheritdoc/>
    public async Task<RegRuTransferState?> GetTransferStateAsync(
        RegRuConnection connection,
        RegRuDomainName domain,
        CancellationToken ct)
    {
        using var envelope = await CallAsync(
            connection,
            RegRuEndpoints.DomainTransferStatus,
            RegRuJson.Write(RegRuWireMapper.ToDomains(domain)),
            ct);
        return IsAbsent(envelope) ? null : RegRuDomainReader.ReadTransfer(RequireSuccess(envelope));
    }

    /// <inheritdoc/>
    public async Task<RegRuOutcome> PurchaseAsync(RegRuConnection connection, RegRuPurchase purchase, CancellationToken ct)
    {
        var function = purchase.Kind == RegRuPurchaseKind.Registration
            ? RegRuEndpoints.DomainCreate
            : RegRuEndpoints.DomainTransfer;
        using var envelope = await CallAsync(connection, function, RegRuJson.Write(RegRuWireMapper.ToOrder(purchase)), ct);
        if (!envelope.IsSuccess)
        {
            return RegRuErrors.OutcomeFor(envelope.ErrorCode);
        }

        // Only an answer that names the bill the order opened counts as bought.
        if (!RegRuJson.TryGet(envelope.Answer, RegRuMembers.BillId, out _))
        {
            throw new RegRuUnexpectedReplyException(RegRuUnexpectedKind.NoProofOfPurchase);
        }

        return RegRuOutcome.Accepted;
    }

    /// <inheritdoc/>
    public async Task<RegRuOutcome> RenewAsync(
        RegRuConnection connection,
        RegRuDomainName domain,
        int years,
        CancellationToken ct)
    {
        using var envelope = await CallAsync(
            connection,
            RegRuEndpoints.ServiceRenew,
            RegRuJson.Write(RegRuWireMapper.ToRenewal(domain, years)),
            ct);
        if (!envelope.IsSuccess)
        {
            return RegRuErrors.OutcomeFor(envelope.ErrorCode);
        }

        var outcome = RegRuItems.OutcomeOf(RegRuItems.Single(envelope.Answer, RegRuMembers.Services));
        if (outcome != RegRuOutcome.Accepted)
        {
            return outcome;
        }

        // A bill that was opened but not paid is a refusal for the balance: the plugin never asks for a bill, so REG.RU
        // only opens one when the prepaid amount is too small. Any other status proves nothing.
        var status = RegRuJson.ReadString(envelope.Answer, RegRuMembers.Status);
        if (status == RegRuMembers.RenewBillOnly)
        {
            return RegRuOutcome.InsufficientFunds;
        }

        if (status != RegRuMembers.RenewSuccess)
        {
            throw new RegRuUnexpectedReplyException(RegRuUnexpectedKind.NoProofOfPurchase);
        }

        return RegRuOutcome.Accepted;
    }

    /// <inheritdoc/>
    public async Task<RegRuOutcome> CancelTransferAsync(
        RegRuConnection connection,
        RegRuDomainName domain,
        CancellationToken ct)
    {
        using var envelope = await CallAsync(
            connection,
            RegRuEndpoints.DomainCancelTransfer,
            RegRuJson.Write(new RegRuDomainRefWire(domain.Full)),
            ct);
        return envelope.IsSuccess ? RegRuOutcome.Accepted : RegRuErrors.OutcomeFor(envelope.ErrorCode);
    }

    /// <inheritdoc/>
    public async Task<RegRuOutcome> SetTransferAuthCodeAsync(
        RegRuConnection connection,
        RegRuDomainName domain,
        string authCode,
        CancellationToken ct)
    {
        using var envelope = await CallAsync(
            connection,
            RegRuEndpoints.DomainNewAuthCode,
            RegRuJson.Write(new RegRuAuthCodeWire(domain.Full, authCode)),
            ct);
        return envelope.IsSuccess ? RegRuOutcome.Accepted : RegRuErrors.OutcomeFor(envelope.ErrorCode);
    }

    /// <inheritdoc/>
    public async Task<RegRuRead<IReadOnlyList<RegRuNameserverHost>>> GetNameserversAsync(
        RegRuConnection connection,
        RegRuDomainName domain,
        CancellationToken ct)
    {
        using var envelope = await CallAsync(
            connection,
            RegRuEndpoints.DomainNameservers,
            RegRuJson.Write(RegRuWireMapper.ToDomains(domain)),
            ct);
        return envelope.IsSuccess
            ? RegRuNameserverReader.Read(envelope.Answer)
            : RegRuRead<IReadOnlyList<RegRuNameserverHost>>.Refused(RegRuErrors.OutcomeFor(envelope.ErrorCode));
    }

    /// <inheritdoc/>
    public async Task<RegRuOutcome> SetNameserversAsync(
        RegRuConnection connection,
        RegRuDomainName domain,
        IReadOnlyList<RegRuNameserverHost> nameservers,
        CancellationToken ct)
    {
        var body = new RegRuNameserversWire(
            [new RegRuDomainRefWire(domain.Full)],
            RegRuWireMapper.ToNameservers(nameservers));
        using var envelope = await CallAsync(connection, RegRuEndpoints.DomainUpdateNameservers, RegRuJson.Write(body), ct);
        return ItemOutcome(envelope, RegRuMembers.Domains);
    }

    /// <inheritdoc/>
    public async Task<RegRuOutcome> RegisterNameserverAsync(
        RegRuConnection connection,
        RegRuDomainName domain,
        string host,
        IReadOnlyList<string> addresses,
        CancellationToken ct)
    {
        var body = new RegRuNameserverHostWire(domain.Full, host, string.Join(',', addresses));
        using var envelope = await CallAsync(connection, RegRuEndpoints.DomainRegisterNameserver, RegRuJson.Write(body), ct);
        return RegistryOutcome(envelope);
    }

    /// <inheritdoc/>
    public async Task<RegRuOutcome> DeleteNameserverAsync(
        RegRuConnection connection,
        RegRuDomainName domain,
        string host,
        string? address,
        CancellationToken ct)
    {
        var body = new RegRuNameserverHostWire(domain.Full, host, address);
        using var envelope = await CallAsync(connection, RegRuEndpoints.DomainDeleteNameserver, RegRuJson.Write(body), ct);
        return RegistryOutcome(envelope);
    }

    /// <inheritdoc/>
    public async Task<RegRuOutcome> SetAutoRenewAsync(
        RegRuConnection connection,
        RegRuDomainName domain,
        bool enabled,
        CancellationToken ct)
    {
        var body = new RegRuFlagWire(domain.Full, enabled ? 1 : 0);
        using var envelope = await CallAsync(connection, RegRuEndpoints.ServiceAutoRenew, RegRuJson.Write(body), ct);
        return envelope.IsSuccess ? RegRuOutcome.Accepted : RegRuErrors.OutcomeFor(envelope.ErrorCode);
    }

    /// <inheritdoc/>
    public async Task<RegRuOutcome> SetWhoisPrivacyAsync(
        RegRuConnection connection,
        RegRuDomainName domain,
        bool enabled,
        CancellationToken ct)
    {
        var body = new RegRuPrivacyWire([new RegRuDomainRefWire(domain.Full)], enabled ? 1 : 0);
        using var envelope = await CallAsync(connection, RegRuEndpoints.DomainPrivatePerson, RegRuJson.Write(body), ct);
        return ItemOutcome(envelope, RegRuMembers.Domains);
    }

    /// <inheritdoc/>
    public async Task<RegRuOutcome> UpdateContactsAsync(
        RegRuConnection connection,
        RegRuContactChange change,
        CancellationToken ct)
    {
        using var envelope = await CallAsync(
            connection,
            RegRuEndpoints.DomainUpdateContacts,
            RegRuJson.Write(RegRuWireMapper.ToContacts(change)),
            ct);
        return ItemOutcome(envelope, RegRuMembers.Domains);
    }

    /// <inheritdoc/>
    public async Task<RegistrarContact?> GetContactAsync(
        RegRuConnection connection,
        RegRuDomainName domain,
        CancellationToken ct)
    {
        using var envelope = await CallAsync(
            connection,
            RegRuEndpoints.ServiceDetails,
            RegRuJson.Write(RegRuWireMapper.ToDomains(domain)),
            ct);
        return IsAbsent(envelope) ? null : RegRuContactReader.Read(RequireSuccess(envelope));
    }

    /// <inheritdoc/>
    public async Task<RegRuRead<RegRuZone>> GetZoneAsync(RegRuConnection connection, RegRuDomainName domain, CancellationToken ct)
    {
        using var envelope = await CallAsync(
            connection,
            RegRuEndpoints.ZoneRecords,
            RegRuJson.Write(RegRuWireMapper.ToDomains(domain)),
            ct);
        return envelope.IsSuccess
            ? RegRuZoneReader.Read(envelope.Answer)
            : RegRuRead<RegRuZone>.Refused(RegRuErrors.OutcomeFor(envelope.ErrorCode));
    }

    /// <inheritdoc/>
    public async Task<RegRuOutcome> ChangeZoneAsync(
        RegRuConnection connection,
        RegRuDomainName domain,
        IReadOnlyList<RegRuZoneChange> changes,
        CancellationToken ct)
    {
        var body = new RegRuZoneUpdateWire(
            [new RegRuDomainRefWire(domain.Full)],
            [.. changes.Select(RegRuWireMapper.ToAction)]);
        using var envelope = await CallAsync(connection, RegRuEndpoints.ZoneUpdate, RegRuJson.Write(body), ct);
        return envelope.IsSuccess ? RegRuZoneReader.ReadChange(envelope.Answer) : RegRuErrors.OutcomeFor(envelope.ErrorCode);
    }

    /// <inheritdoc/>
    public async Task<RegRuRead<IReadOnlyList<RegistrarDsRecord>>> GetDnssecAsync(
        RegRuConnection connection,
        RegRuDomainName domain,
        CancellationToken ct)
    {
        using var status = await CallAsync(
            connection,
            RegRuEndpoints.DnssecStatus,
            RegRuJson.Write(RegRuWireMapper.ToDomains(domain)),
            ct);
        if (!status.IsSuccess)
        {
            return RegRuRead<IReadOnlyList<RegistrarDsRecord>>.Refused(RegRuErrors.OutcomeFor(status.ErrorCode));
        }

        var (outcome, word) = RegRuDnssecReader.ReadStatus(status.Answer);
        if (outcome != RegRuOutcome.Accepted)
        {
            return RegRuRead<IReadOnlyList<RegistrarDsRecord>>.Refused(outcome);
        }

        switch (word)
        {
            case RegRuMembers.DnssecDisabled:
                return RegRuRead<IReadOnlyList<RegistrarDsRecord>>.Found([]);
            case RegRuMembers.DnssecEnabled:
                using (var records = await CallAsync(
                    connection,
                    RegRuEndpoints.DnssecRecords,
                    RegRuJson.Write(RegRuWireMapper.ToDomains(domain)),
                    ct))
                {
                    return records.IsSuccess
                        ? RegRuDnssecReader.ReadRecords(records.Answer)
                        : RegRuRead<IReadOnlyList<RegistrarDsRecord>>.Refused(RegRuErrors.OutcomeFor(records.ErrorCode));
                }

            case RegRuMembers.DnssecUpdating:
                throw new RegRuUnexpectedReplyException(RegRuUnexpectedKind.DnssecInProgress);
            default:
                throw new RegRuUnexpectedReplyException(RegRuUnexpectedKind.UnreadableDnssec);
        }
    }

    /// <inheritdoc/>
    public async Task<RegRuOutcome> SetDnssecAsync(
        RegRuConnection connection,
        RegRuDomainName domain,
        IReadOnlyList<RegistrarDsRecord> records,
        CancellationToken ct)
    {
        using var envelope = records.Count == 0
            ? await CallAsync(
                connection,
                RegRuEndpoints.DnssecDisable,
                RegRuJson.Write(RegRuWireMapper.ToDomains(domain)),
                ct)
            : await CallAsync(
                connection,
                RegRuEndpoints.DnssecAddKeys,
                RegRuJson.Write(new RegRuDnssecKeysWire(
                    [new RegRuDnssecDomainWire(domain.Full, [.. records.Select(record => RegRuDnssecReader.Write(domain, record))])])),
                ct);
        return ItemOutcome(envelope, RegRuMembers.Domains);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<RegRuTldPrice>> GetPricesAsync(RegRuConnection connection, CancellationToken ct)
    {
        using var envelope = await CallAsync(
            connection,
            RegRuEndpoints.DomainPrices,
            RegRuJson.Write(new RegRuPricesWire(WithRenewalPrices, RegRuMoney.ApiCurrency)),
            ct);
        return RegRuCatalogReader.ReadPrices(RequireSuccess(envelope), RegRuMoney.ApiCurrency);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<RegRuSuggestion>> GetSuggestionsAsync(
        RegRuConnection connection,
        string query,
        IReadOnlyList<string> zones,
        CancellationToken ct)
    {
        var body = new RegRuSuggestWire(query, zones.Count == 0 ? null : zones);
        using var envelope = await CallAsync(connection, RegRuEndpoints.DomainSuggest, RegRuJson.Write(body), ct);
        return RegRuCatalogReader.ReadSuggestions(RequireSuccess(envelope));
    }

    /// <inheritdoc/>
    public async Task<RegRuBalance> GetBalanceAsync(RegRuConnection connection, CancellationToken ct)
    {
        using var envelope = await CallAsync(
            connection,
            RegRuEndpoints.UserBalance,
            RegRuJson.Write(new RegRuBalanceWire(RegRuMoney.ApiCurrency)),
            ct);
        return RegRuCatalogReader.ReadBalance(RequireSuccess(envelope), RegRuMoney.ApiCurrency);
    }

    /// <summary>
    /// Requires a read to have worked: a failure of the whole call that is not one of the known stops, such as a
    /// parameter REG.RU does not take, settles nothing the plugin can use.
    /// </summary>
    /// <param name="envelope">The envelope of the call.</param>
    /// <returns>The answer of the call.</returns>
    /// <exception cref="RegRuUnexpectedReplyException">The call failed.</exception>
    private static JsonElement RequireSuccess(RegRuEnvelope envelope)
    {
        return envelope.IsSuccess
            ? envelope.Answer
            : throw new RegRuUnexpectedReplyException(RegRuUnexpectedKind.UnreadableAnswer);
    }

    /// <summary>Tells whether the whole call failed because the account holds no such domain.</summary>
    /// <param name="envelope">The envelope of the call.</param>
    /// <returns><see langword="true"/> for a failure whose code says the domain is not the account's.</returns>
    private static bool IsAbsent(RegRuEnvelope envelope)
    {
        return !envelope.IsSuccess && RegRuErrors.OutcomeFor(envelope.ErrorCode) == RegRuOutcome.NotFound;
    }

    /// <summary>Tells how REG.RU answered a change of one domain.</summary>
    /// <param name="envelope">The envelope of the call.</param>
    /// <param name="member">The array of results the function answers with.</param>
    /// <returns>The outcome of the call, or of its one item when the call worked.</returns>
    private static RegRuOutcome ItemOutcome(RegRuEnvelope envelope, string member)
    {
        return envelope.IsSuccess
            ? RegRuItems.OutcomeOf(RegRuItems.Single(envelope.Answer, member))
            : RegRuErrors.OutcomeFor(envelope.ErrorCode);
    }

    /// <summary>
    /// Tells how the registry answered a change of a nameserver host. REG.RU relays the answer of the registry in
    /// <c>resp</c>, whose <c>status</c> says whether the host was taken.
    /// </summary>
    /// <param name="envelope">The envelope of the call.</param>
    /// <returns>Accepted when the registry took the change, or the outcome of the code or of a status that is not success.</returns>
    /// <exception cref="RegRuUnexpectedReplyException">The answer carries no status of the registry.</exception>
    private static RegRuOutcome RegistryOutcome(RegRuEnvelope envelope)
    {
        if (!envelope.IsSuccess)
        {
            return RegRuErrors.OutcomeFor(envelope.ErrorCode);
        }

        if (!RegRuJson.TryGet(envelope.Answer, RegRuMembers.Resp, out var resp)
            || RegRuJson.ReadString(resp, RegRuMembers.Status) is not { } status)
        {
            throw new RegRuUnexpectedReplyException(RegRuUnexpectedKind.UnreadableAnswer);
        }

        return status == RegRuMembers.Success ? RegRuOutcome.Accepted : RegRuOutcome.Declined;
    }

    /// <summary>Calls one function and reads the envelope of the answer.</summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="function">The function.</param>
    /// <param name="inputJson">The parameters as JSON, or <see langword="null"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The envelope; the caller disposes it.</returns>
    private async Task<RegRuEnvelope> CallAsync(
        RegRuConnection connection,
        string function,
        string? inputJson,
        CancellationToken ct)
    {
        var reply = await _http.SendAsync(connection, function, inputJson, ct);
        _logger.LogDebug("REG.RU {Function} answered {Status}.", function, (int)reply.Status);
        return RegRuEnvelope.Read(reply);
    }
}
