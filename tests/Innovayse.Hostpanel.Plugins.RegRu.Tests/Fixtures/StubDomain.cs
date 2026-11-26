using System.Text.Json.Nodes;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Fixtures;

/// <summary>A domain the stand-in REG.RU holds for the account, with the state a change of it leaves behind.</summary>
public sealed class StubDomain
{
    /// <summary>Gets or sets the name in the ASCII form the plugin sends.</summary>
    public required string Name { get; set; }

    /// <summary>Gets or sets the state letter the service list shows; <c>A</c> is active.</summary>
    public string State { get; set; } = "A";

    /// <summary>Gets or sets when the domain was registered.</summary>
    public DateTime Created { get; set; } = new DateTime(2024, 3, 15, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// Gets or sets when the registration ends; <see langword="null"/> leaves the member out of the service list.
    /// </summary>
    public DateTime? Expires { get; set; } = new DateTime(2027, 3, 15, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>Gets or sets the details REG.RU shows for the service, such as the contact fields of the holder.</summary>
    public JsonObject? Details { get; set; }

    /// <summary>Gets the nameservers last written, in order.</summary>
    public List<string> NameServers { get; } = [];

    /// <summary>
    /// Gets the addresses REG.RU lists for the nameservers that live under the domain, by host name. It lists them only
    /// for a host the domain delegates to.
    /// </summary>
    public Dictionary<string, List<string>> NameServerAddresses { get; } = [];

    /// <summary>Gets the hosts registered under the domain with <c>domain/register_ns</c>, by host name.</summary>
    public Dictionary<string, List<string>> Hosts { get; } = [];

    /// <summary>Gets or sets a value indicating whether the automatic renewal at REG.RU is on.</summary>
    public bool AutoRenew { get; set; }

    /// <summary>Gets or sets a value indicating whether the contact data is hidden in WHOIS.</summary>
    public bool PrivatePerson { get; set; }

    /// <summary>Gets or sets the time to live text the zone shows.</summary>
    public string ZoneTtl { get; set; } = "1d";

    /// <summary>Gets or sets the records of the zone; <see langword="null"/> means REG.RU hosts no zone for the domain.</summary>
    public List<StubRecord>? Records { get; set; } = [];

    /// <summary>Gets or sets the DNSSEC status word.</summary>
    public string DnssecStatus { get; set; } = "disabled";

    /// <summary>Gets the delegation signer lines the domain has, as REG.RU lists them.</summary>
    public List<string> DsLines { get; } = [];

    /// <summary>Gets or sets a value indicating whether the domain uses the nameservers of REG.RU.</summary>
    public bool UsesRegRuNameservers { get; set; }

    /// <summary>Gets the contacts last written by a registration or a change, by field name.</summary>
    public Dictionary<string, string> Contacts { get; } = [];
}
