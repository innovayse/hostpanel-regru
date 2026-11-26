namespace Innovayse.Hostpanel.Plugins.RegRu.Domain;

/// <summary>The records of one DNS zone as REG.RU holds them.</summary>
/// <param name="Records">The records of a type the plugin offers, in the order REG.RU lists them.</param>
/// <param name="Ttl">
/// The time to live of the whole zone in seconds, or zero when REG.RU states none the plugin can read; REG.RU keeps one
/// value for every record.
/// </param>
public sealed record RegRuZone(IReadOnlyList<RegRuZoneRecord> Records, int Ttl)
{
    /// <summary>Tells whether the zone holds a record with the same type, host, value and priority.</summary>
    /// <param name="record">The record to look for.</param>
    /// <returns><see langword="true"/> when the zone holds it.</returns>
    public bool Contains(RegRuZoneRecord record)
    {
        return Records.Any(candidate => candidate.IsSameRecord(record));
    }
}
