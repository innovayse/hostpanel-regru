using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.RegRu.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;
using ActionResult = Hostpanel.Sdk.Plugins.Results.OperationResult<Hostpanel.Sdk.Plugins.Enums.RegistrarRefusalReason>;

namespace Innovayse.Hostpanel.Plugins.RegRu.Application;

/// <summary>
/// The operations on the DNS zone of a domain. REG.RU hosts a zone only for a domain that uses its nameservers, and keeps
/// one time to live for the whole zone, so a record has none of its own: a read states the zone value and a write
/// ignores the value of the host. Each change reads the zone first, so a repeat of an add, a change or a removal ends in
/// the same state and answers already applied, and sends the steps of one change in a single request, in order.
/// </summary>
internal sealed class RegRuZoneOperations
{
    /// <summary>The door to the REG.RU API.</summary>
    private readonly IRegRuApi _api;

    /// <summary>Builds the connection every operation needs.</summary>
    private readonly RegRuCallRunner _runner;

    /// <summary>Initializes a new instance of the <see cref="RegRuZoneOperations"/> class.</summary>
    /// <param name="api">The door to the REG.RU API.</param>
    /// <param name="runner">Builds the connection every operation needs.</param>
    public RegRuZoneOperations(IRegRuApi api, RegRuCallRunner runner)
    {
        _api = api;
        _runner = runner;
    }

    /// <summary>Reads the records of the zone.</summary>
    /// <param name="context">The account and the domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The records of a type the host knows, or not found when the account does not hold the domain.</returns>
    public async Task<ValueResult<IReadOnlyList<RegistrarDnsRecord>, RegistrarRefusalReason>> GetDnsRecordsAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return await _runner.RunOnDomainAsync(
            context.Connection,
            context.Domain.Name,
            async (connection, name) =>
            {
                var read = await _api.GetZoneAsync(connection, name, ct);
                if (read.Value is not { } zone)
                {
                    return read.Outcome == RegRuOutcome.NotFound
                        ? ValueResult<IReadOnlyList<RegistrarDnsRecord>, RegistrarRefusalReason>.NotFound()
                        : ValueResult<IReadOnlyList<RegistrarDnsRecord>, RegistrarRefusalReason>.Refused(
                            RegistrarRefusalReason.Other);
                }

                var known = zone.Records.Select(record => RegRuRecordMapper.ToRegistrar(record, zone.Ttl));
                IReadOnlyList<RegistrarDnsRecord> records = [.. known.OfType<RegistrarDnsRecord>()];
                return ValueResult<IReadOnlyList<RegistrarDnsRecord>, RegistrarRefusalReason>.Done(records);
            },
            ValueResult<IReadOnlyList<RegistrarDnsRecord>, RegistrarRefusalReason>.Refused,
            ValueResult<IReadOnlyList<RegistrarDnsRecord>, RegistrarRefusalReason>.NotFound);
    }

    /// <summary>Adds a record to the zone.</summary>
    /// <param name="context">The account, the domain and the record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Done, already applied when the zone holds a record with the same type, host, value and priority, not found, or a
    /// refusal for a record that is not complete.
    /// </returns>
    public async Task<ActionResult> AddDnsRecordAsync(RegistrarDnsRecordContext context, CancellationToken ct)
    {
        var record = RegRuRecordMapper.ToZone(context.Record);
        if (!record.IsValid())
        {
            return ActionResult.Refused(RegistrarRefusalReason.DnsRecordInvalid);
        }

        return await _runner.RunOnDomainAsync(
            context.Connection,
            context.Domain.Name,
            async (connection, name) =>
            {
                var read = await _api.GetZoneAsync(connection, name, ct);
                if (read.Value is not { } zone)
                {
                    return RegRuOutcomes.ResultForChange(read.Outcome, RegistrarRefusalReason.DnsRecordInvalid);
                }

                return zone.Contains(record)
                    ? ActionResult.AlreadyDone()
                    : await WriteAsync(connection, name, [new RegRuZoneChange(false, record)], ct);
            },
            ActionResult.Refused,
            ActionResult.NotFound);
    }

    /// <summary>Changes a record of the zone: removes the current one and adds the updated one in a single request.</summary>
    /// <param name="context">The account, the domain, the record as it is now and the content it should have.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Done, already applied when the updated record is in the zone and the current one is gone, or when both name the
    /// same record (REG.RU keeps the time to live for the whole zone, so a change of only that is no change), not found
    /// when neither is in the zone, or a refusal for a record that is not complete.
    /// </returns>
    public async Task<ActionResult> UpdateDnsRecordAsync(RegistrarDnsRecordUpdateContext context, CancellationToken ct)
    {
        var current = RegRuRecordMapper.ToZone(context.Current);
        var updated = RegRuRecordMapper.ToZone(context.Updated);
        if (!updated.IsValid())
        {
            return ActionResult.Refused(RegistrarRefusalReason.DnsRecordInvalid);
        }

        return await _runner.RunOnDomainAsync(
            context.Connection,
            context.Domain.Name,
            async (connection, name) =>
            {
                var read = await _api.GetZoneAsync(connection, name, ct);
                if (read.Value is not { } zone)
                {
                    return RegRuOutcomes.ResultForChange(read.Outcome, RegistrarRefusalReason.DnsRecordInvalid);
                }

                if (!zone.Contains(current))
                {
                    // An earlier attempt that changed the record leaves the updated one and no current one.
                    return zone.Contains(updated) ? ActionResult.AlreadyDone() : ActionResult.NotFound();
                }

                if (current.IsSameRecord(updated))
                {
                    return ActionResult.AlreadyDone();
                }

                return await WriteAsync(
                    connection,
                    name,
                    [new RegRuZoneChange(true, current), new RegRuZoneChange(false, updated)],
                    ct);
            },
            ActionResult.Refused,
            ActionResult.NotFound);
    }

    /// <summary>Removes a record from the zone.</summary>
    /// <param name="context">The account, the domain and the record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Done, already applied when the record is gone, or not found when the account does not hold the domain.</returns>
    public async Task<ActionResult> DeleteDnsRecordAsync(RegistrarDnsRecordRemovalContext context, CancellationToken ct)
    {
        var record = RegRuRecordMapper.ToZone(context.Record);
        return await _runner.RunOnDomainAsync(
            context.Connection,
            context.Domain.Name,
            async (connection, name) =>
            {
                var read = await _api.GetZoneAsync(connection, name, ct);
                if (read.Value is not { } zone)
                {
                    return RegRuOutcomes.ResultForChange(read.Outcome, RegistrarRefusalReason.DnsRecordInvalid);
                }

                return zone.Contains(record)
                    ? await WriteAsync(connection, name, [new RegRuZoneChange(true, record)], ct)
                    : ActionResult.AlreadyDone();
            },
            ActionResult.Refused,
            ActionResult.NotFound);
    }

    /// <summary>Sends the steps of one change.</summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="domain">The domain name.</param>
    /// <param name="changes">The steps, in the order they run.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Done, not found, or a refusal.</returns>
    private async Task<ActionResult> WriteAsync(
        RegRuConnection connection,
        RegRuDomainName domain,
        IReadOnlyList<RegRuZoneChange> changes,
        CancellationToken ct)
    {
        var outcome = await _api.ChangeZoneAsync(connection, domain, changes, ct);
        return RegRuOutcomes.ResultForChange(outcome, RegistrarRefusalReason.DnsRecordInvalid);
    }
}
