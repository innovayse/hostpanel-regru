namespace Innovayse.Hostpanel.Plugins.RegRu.Domain;

/// <summary>
/// One record of the DNS zone REG.RU hosts for a domain. REG.RU keeps one time to live for the whole zone, so a record
/// has none of its own. The type stays text so a record of a type the plugin does not offer is read and kept apart.
/// </summary>
/// <param name="Type">The record type as REG.RU spells it, for example <c>A</c> or <c>MX</c>.</param>
/// <param name="Host">The host name relative to the zone, <c>@</c> for the zone itself.</param>
/// <param name="Value">The address, name or text the record holds.</param>
/// <param name="Priority">The priority of an MX or SRV record, or <see langword="null"/> for any other type.</param>
public sealed record RegRuZoneRecord(string Type, string Host, string Value, int? Priority)
{
    /// <summary>The host REG.RU shows for the zone itself.</summary>
    public const string ApexHost = "@";

    /// <summary>
    /// Tells whether another record is the same one: the same type, host and value, and the same priority for a type
    /// that has one.
    /// </summary>
    /// <param name="other">The record to compare with.</param>
    /// <returns><see langword="true"/> when both name the same record.</returns>
    public bool IsSameRecord(RegRuZoneRecord other)
    {
        return string.Equals(Type, other.Type, StringComparison.OrdinalIgnoreCase)
            && string.Equals(Host, other.Host, StringComparison.OrdinalIgnoreCase)
            && string.Equals(Value, other.Value, StringComparison.Ordinal)
            && (!RegRuRecordTypes.HasPriority(Type) || Priority == other.Priority);
    }

    /// <summary>
    /// Tells whether the record is complete enough to be written: it has a type, host and value, a priority of zero or
    /// more when its type has one, and for an SRV or CAA record a value that splits into the parts REG.RU takes.
    /// </summary>
    /// <returns><see langword="true"/> when the record can be sent.</returns>
    public bool IsValid()
    {
        var complete = !string.IsNullOrWhiteSpace(Type)
            && !string.IsNullOrWhiteSpace(Host)
            && !string.IsNullOrWhiteSpace(Value);
        if (!complete || Priority is < 0)
        {
            return false;
        }

        if (RegRuRecordTypes.HasPriority(Type) && Priority is null)
        {
            return false;
        }

        if (string.Equals(Type, RegRuRecordTypes.Srv, StringComparison.OrdinalIgnoreCase))
        {
            return RegRuRecordValues.TryReadSrv(Value, out _, out _, out _);
        }

        return !string.Equals(Type, RegRuRecordTypes.Caa, StringComparison.OrdinalIgnoreCase)
            || RegRuRecordValues.TryReadCaa(Value, out _, out _, out _);
    }
}
