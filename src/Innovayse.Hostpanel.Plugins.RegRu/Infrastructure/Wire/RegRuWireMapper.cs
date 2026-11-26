using Innovayse.Hostpanel.Plugins.RegRu.Domain;

namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Wire;

/// <summary>
/// The one place the shapes of the plugin are turned into the parameters of REG.RU. A name goes in its ASCII form,
/// because REG.RU takes <c>xn--</c> names and lists them back in the same form.
/// </summary>
internal static class RegRuWireMapper
{
    /// <summary>The nameserver field names REG.RU gives the first four nameservers of a domain.</summary>
    private static readonly string[] NameserverFields = ["ns0", "ns1", "ns2", "ns3"];

    /// <summary>Names one domain for a function that takes a list of domains.</summary>
    /// <param name="domain">The domain.</param>
    /// <returns>The parameters.</returns>
    public static RegRuDomainsWire ToDomains(RegRuDomainName domain)
    {
        return new RegRuDomainsWire([new RegRuDomainRefWire(domain.Full)]);
    }

    /// <summary>Builds the parameters of a registration or a transfer.</summary>
    /// <param name="purchase">The order.</param>
    /// <returns>The parameters.</returns>
    public static RegRuOrderWire ToOrder(RegRuPurchase purchase)
    {
        var contacts = RegRuContactMapper.ToFields(
            purchase.Domain,
            purchase.Contact,
            purchase.Roles,
            purchase.Attributes);
        return new RegRuOrderWire(
            purchase.Domain.Full,
            purchase.Years,
            contacts,
            purchase.Nameservers.Count == 0 ? null : ToNameservers(purchase.Nameservers),
            purchase.AuthCode);
    }

    /// <summary>Builds the parameters of a renewal.</summary>
    /// <param name="domain">The domain.</param>
    /// <param name="years">The term in years.</param>
    /// <returns>The parameters.</returns>
    public static RegRuRenewWire ToRenewal(RegRuDomainName domain, int years)
    {
        return new RegRuRenewWire([new RegRuDomainRefWire(domain.Full)], years);
    }

    /// <summary>Builds the parameters of a change of the contacts.</summary>
    /// <param name="change">The change.</param>
    /// <returns>The parameters.</returns>
    public static RegRuContactsWire ToContacts(RegRuContactChange change)
    {
        var contacts = RegRuContactMapper.ToFields(change.Domain, change.Contact, change.Roles, change.Attributes);
        return new RegRuContactsWire([new RegRuDomainRefWire(change.Domain.Full)], contacts);
    }

    /// <summary>Names the nameservers by the field names REG.RU gives them.</summary>
    /// <param name="nameservers">The list, in order; at most four.</param>
    /// <returns>The nameservers by field name.</returns>
    public static Dictionary<string, string> ToNameservers(IReadOnlyList<string> nameservers)
    {
        return ToNameservers([.. nameservers.Select(name => new RegRuNameserverHost(name, []))]);
    }

    /// <summary>
    /// Names the nameservers by the field names REG.RU gives them, each with the field of its addresses when it has any.
    /// </summary>
    /// <param name="nameservers">The list, in order; at most four.</param>
    /// <returns>The nameservers by field name: <c>ns0</c> and <c>ns0ip</c>, <c>ns1</c> and <c>ns1ip</c> and so on.</returns>
    public static Dictionary<string, string> ToNameservers(IReadOnlyList<RegRuNameserverHost> nameservers)
    {
        var fields = new Dictionary<string, string>();
        for (var index = 0; index < nameservers.Count; index++)
        {
            fields[NameserverFields[index]] = nameservers[index].Name.Trim();
            if (nameservers[index].Addresses.Count > 0)
            {
                fields[$"{NameserverFields[index]}ip"] = string.Join(',', nameservers[index].Addresses);
            }
        }

        return fields;
    }

    /// <summary>Builds one step of a change of the zone.</summary>
    /// <param name="change">The step.</param>
    /// <returns>The step as REG.RU takes it.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The record has a type the plugin does not offer.</exception>
    public static RegRuZoneActionWire ToAction(RegRuZoneChange change)
    {
        var record = change.Record;
        if (change.Remove)
        {
            // A removal names the record by its type and content, and by its priority when the type has one.
            return Empty("remove_record") with
            {
                Subdomain = record.Host,
                RecordType = record.Type.ToUpperInvariant(),
                Content = record.Value,
                Priority = RegRuRecordTypes.HasPriority(record.Type) ? record.Priority : null,
            };
        }

        return record.Type.ToUpperInvariant() switch
        {
            RegRuRecordTypes.A => Empty("add_alias") with { Subdomain = record.Host, Ipaddr = record.Value },
            RegRuRecordTypes.Aaaa => Empty("add_aaaa") with { Subdomain = record.Host, Ipaddr = record.Value },
            RegRuRecordTypes.Cname => Empty("add_cname") with
            {
                Subdomain = record.Host,
                CanonicalName = record.Value,
            },
            RegRuRecordTypes.Mx => Empty("add_mx") with
            {
                Subdomain = record.Host,
                MailServer = record.Value,
                Priority = record.Priority,
            },
            RegRuRecordTypes.Txt => Empty("add_txt") with { Subdomain = record.Host, Text = record.Value },
            RegRuRecordTypes.Ns => Empty("add_ns") with { Subdomain = record.Host, DnsServer = record.Value },
            RegRuRecordTypes.Srv => ToSrv(record),
            RegRuRecordTypes.Caa => ToCaa(record),
            _ => throw new ArgumentOutOfRangeException(nameof(change), record.Type, "The record type is not known."),
        };
    }

    /// <summary>Builds the step that adds an SRV record.</summary>
    /// <param name="record">The record; its value is <c>weight port target</c>.</param>
    /// <returns>The step.</returns>
    /// <exception cref="ArgumentException">The value does not hold the three parts.</exception>
    private static RegRuZoneActionWire ToSrv(RegRuZoneRecord record)
    {
        if (!RegRuRecordValues.TryReadSrv(record.Value, out var weight, out var port, out var target))
        {
            throw new ArgumentException("The SRV record has no weight, port and target.", nameof(record));
        }

        return Empty("add_srv") with
        {
            Service = record.Host,
            Priority = record.Priority,
            Weight = weight,
            Port = port,
            Target = target,
        };
    }

    /// <summary>Builds the step that adds a CAA record.</summary>
    /// <param name="record">The record; its value is <c>flags tag value</c>.</param>
    /// <returns>The step.</returns>
    /// <exception cref="ArgumentException">The value does not hold the three parts.</exception>
    private static RegRuZoneActionWire ToCaa(RegRuZoneRecord record)
    {
        if (!RegRuRecordValues.TryReadCaa(record.Value, out var flags, out var tag, out var authority))
        {
            throw new ArgumentException("The CAA record has no flags, tag and value.", nameof(record));
        }

        return Empty("add_caa") with { Subdomain = record.Host, Flags = flags, Tag = tag, Value = authority };
    }

    /// <summary>Starts a step of a given kind with no member filled.</summary>
    /// <param name="action">The kind.</param>
    /// <returns>The step.</returns>
    private static RegRuZoneActionWire Empty(string action)
    {
        return new RegRuZoneActionWire(
            action,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null);
    }
}
