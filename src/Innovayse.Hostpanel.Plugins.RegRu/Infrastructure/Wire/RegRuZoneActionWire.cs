namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Wire;

/// <summary>
/// One step of <c>zone/update_records</c>. The step names its kind in <paramref name="Action"/> and fills the members
/// that kind takes; the others stay <see langword="null"/> and are left out of the JSON.
/// </summary>
/// <param name="Action">The kind, for example <c>add_alias</c> or <c>remove_record</c>.</param>
/// <param name="Subdomain">The host the record is on, <c>@</c> for the zone itself.</param>
/// <param name="Ipaddr">The address of an A or AAAA record.</param>
/// <param name="CanonicalName">The target of a CNAME record.</param>
/// <param name="MailServer">The mail server of an MX record.</param>
/// <param name="DnsServer">The nameserver of an NS record.</param>
/// <param name="Text">The text of a TXT record.</param>
/// <param name="Service">The service and protocol of an SRV record, for example <c>_sip._udp</c>.</param>
/// <param name="Priority">The priority of an MX or SRV record.</param>
/// <param name="Weight">The weight of an SRV record.</param>
/// <param name="Target">The target host of an SRV record.</param>
/// <param name="Port">The port of an SRV record.</param>
/// <param name="Flags">The flags of a CAA record.</param>
/// <param name="Tag">The tag of a CAA record.</param>
/// <param name="Value">The value of a CAA record.</param>
/// <param name="RecordType">The type of the record a removal names.</param>
/// <param name="Content">The content of the record a removal names.</param>
internal sealed record RegRuZoneActionWire(
    string Action,
    string? Subdomain,
    string? Ipaddr,
    string? CanonicalName,
    string? MailServer,
    string? DnsServer,
    string? Text,
    string? Service,
    int? Priority,
    int? Weight,
    string? Target,
    int? Port,
    int? Flags,
    string? Tag,
    string? Value,
    string? RecordType,
    string? Content);
