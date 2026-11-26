using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.RegRu.Domain;

namespace Innovayse.Hostpanel.Plugins.RegRu.Application;

/// <summary>
/// The one place a DNS record is turned from the shape of the host into the shape of REG.RU and back.
/// </summary>
internal static class RegRuRecordMapper
{
    /// <summary>
    /// Converts a record of the host. The registrar side id is not used: REG.RU has none the host could know, and its
    /// time to live belongs to the zone.
    /// </summary>
    /// <param name="record">The record as the host sends it.</param>
    /// <returns>The record for the zone.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The record type is not one of the types of the host.</exception>
    public static RegRuZoneRecord ToZone(RegistrarDnsRecord record)
    {
        var type = record.Type switch
        {
            RegistrarDnsRecordType.A => RegRuRecordTypes.A,
            RegistrarDnsRecordType.Aaaa => RegRuRecordTypes.Aaaa,
            RegistrarDnsRecordType.Cname => RegRuRecordTypes.Cname,
            RegistrarDnsRecordType.Mx => RegRuRecordTypes.Mx,
            RegistrarDnsRecordType.Txt => RegRuRecordTypes.Txt,
            RegistrarDnsRecordType.Ns => RegRuRecordTypes.Ns,
            RegistrarDnsRecordType.Srv => RegRuRecordTypes.Srv,
            RegistrarDnsRecordType.Caa => RegRuRecordTypes.Caa,
            _ => throw new ArgumentOutOfRangeException(nameof(record), record.Type, "The record type is not known."),
        };

        return new RegRuZoneRecord(type, record.Host, record.Value, record.Priority);
    }

    /// <summary>Converts a record of the zone.</summary>
    /// <param name="record">The record as REG.RU lists it.</param>
    /// <param name="ttl">The time to live of the zone in seconds, which every record of it has.</param>
    /// <returns>
    /// The record for the host, or <see langword="null"/> when its type is one the host has no value for.
    /// </returns>
    public static RegistrarDnsRecord? ToRegistrar(RegRuZoneRecord record, int ttl)
    {
        RegistrarDnsRecordType? type = record.Type.ToUpperInvariant() switch
        {
            RegRuRecordTypes.A => RegistrarDnsRecordType.A,
            RegRuRecordTypes.Aaaa => RegistrarDnsRecordType.Aaaa,
            RegRuRecordTypes.Cname => RegistrarDnsRecordType.Cname,
            RegRuRecordTypes.Mx => RegistrarDnsRecordType.Mx,
            RegRuRecordTypes.Txt => RegistrarDnsRecordType.Txt,
            RegRuRecordTypes.Ns => RegistrarDnsRecordType.Ns,
            RegRuRecordTypes.Srv => RegistrarDnsRecordType.Srv,
            RegRuRecordTypes.Caa => RegistrarDnsRecordType.Caa,
            _ => null,
        };

        return type is null
            ? null
            : new RegistrarDnsRecord(null, type.Value, record.Host, record.Value, ttl, record.Priority);
    }
}
