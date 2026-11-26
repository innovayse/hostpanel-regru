using Innovayse.Hostpanel.Plugins.RegRu.Domain;

namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Configuration;

/// <summary>
/// The functions of REG.API 2 the plugin calls, and the way an address is put together. Every function is a POST to the
/// API address followed by its name. No address built here carries a secret.
/// </summary>
internal static class RegRuEndpoints
{
    /// <summary>Checks the login and the password without reading or changing anything.</summary>
    public const string Nop = "nop";

    /// <summary>The availability check of names.</summary>
    public const string DomainCheck = "domain/check";

    /// <summary>The registration of a domain.</summary>
    public const string DomainCreate = "domain/create";

    /// <summary>The transfer of a domain in.</summary>
    public const string DomainTransfer = "domain/transfer";

    /// <summary>The state of a transfer in.</summary>
    public const string DomainTransferStatus = "domain/get_transfer_status";

    /// <summary>The cancelling of a transfer in that has not completed.</summary>
    public const string DomainCancelTransfer = "domain/cancel_transfer";

    /// <summary>The replacement of the authorization code of a transfer in.</summary>
    public const string DomainNewAuthCode = "domain/set_new_authinfo";

    /// <summary>The nameservers of a domain, with the addresses of the ones under the domain.</summary>
    public const string DomainNameservers = "domain/get_nss";

    /// <summary>The replacement of the nameservers of a domain.</summary>
    public const string DomainUpdateNameservers = "domain/update_nss";

    /// <summary>The registration of a nameserver host under an international domain.</summary>
    public const string DomainRegisterNameserver = "domain/register_ns";

    /// <summary>The deletion of a nameserver host under an international domain.</summary>
    public const string DomainDeleteNameserver = "domain/delete_ns";

    /// <summary>The replacement of the contacts of a domain.</summary>
    public const string DomainUpdateContacts = "domain/update_contacts";

    /// <summary>The switch that hides the contact data of a person in WHOIS.</summary>
    public const string DomainPrivatePerson = "domain/update_private_person_flag";

    /// <summary>The price list of every zone.</summary>
    public const string DomainPrices = "domain/get_prices";

    /// <summary>The suggestions of names.</summary>
    public const string DomainSuggest = "domain/get_suggest";

    /// <summary>The information of services: the dates and the state of a domain.</summary>
    public const string ServiceInfo = "service/get_info";

    /// <summary>The list of the services of the account.</summary>
    public const string ServiceList = "service/get_list";

    /// <summary>The details of a service: the contacts of a domain.</summary>
    public const string ServiceDetails = "service/get_details";

    /// <summary>The renewal of a service.</summary>
    public const string ServiceRenew = "service/renew";

    /// <summary>The switch of the automatic renewal of a service.</summary>
    public const string ServiceAutoRenew = "service/set_autorenew_flag";

    /// <summary>The records of the DNS zone of a domain.</summary>
    public const string ZoneRecords = "zone/get_resource_records";

    /// <summary>The steps that add and remove records of a zone.</summary>
    public const string ZoneUpdate = "zone/update_records";

    /// <summary>The DNSSEC status of a domain.</summary>
    public const string DnssecStatus = "dnssec/get_status";

    /// <summary>The DNSSEC records of a domain.</summary>
    public const string DnssecRecords = "dnssec/get_records";

    /// <summary>The DNSSEC keys passed to the parent zone of a domain.</summary>
    public const string DnssecAddKeys = "dnssec/add_keys";

    /// <summary>The switch that turns DNSSEC off for a domain.</summary>
    public const string DnssecDisable = "dnssec/disable";

    /// <summary>The prepaid balance of the account.</summary>
    public const string UserBalance = "user/get_balance";

    /// <summary>Builds the absolute address of a function.</summary>
    /// <param name="connection">The account and the address of the API.</param>
    /// <param name="function">The function, for example <c>domain/check</c>.</param>
    /// <returns>The absolute address; it is never logged.</returns>
    public static string Url(RegRuConnection connection, string function)
    {
        return $"{connection.ApiUrl}/{function}";
    }
}
