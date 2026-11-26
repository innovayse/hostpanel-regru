namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Json;

/// <summary>
/// The names of the members the readers look for in the JSON of REG.RU, written once. Wire records that are sent to
/// REG.RU keep the spelling in their own property names.
/// </summary>
internal static class RegRuMembers
{
    /// <summary>The verdict of the whole call, and of one item of a batch.</summary>
    public const string Result = "result";

    /// <summary>The value of <see cref="Result"/> when a call or an item worked.</summary>
    public const string Success = "success";

    /// <summary>The value of <see cref="Result"/> when a call or an item failed.</summary>
    public const string Error = "error";

    /// <summary>The value of <see cref="Result"/> of a name that can be registered.</summary>
    public const string Available = "Available";

    /// <summary>The code of a failure.</summary>
    public const string ErrorCode = "error_code";

    /// <summary>The answer of a call.</summary>
    public const string Answer = "answer";

    /// <summary>The per-domain results of a domain, zone or DNSSEC function.</summary>
    public const string Domains = "domains";

    /// <summary>The per-service results of a service function.</summary>
    public const string Services = "services";

    /// <summary>The name of a domain.</summary>
    public const string Dname = "dname";

    /// <summary>The state of a service; <c>A</c> is active.</summary>
    public const string State = "state";

    /// <summary>The state letter of a service whose domain is not registered or transferred yet.</summary>
    public const string InactiveState = "N";

    /// <summary>The state letter of an active service.</summary>
    public const string ActiveState = "A";

    /// <summary>The state letter of a suspended service.</summary>
    public const string SuspendedState = "S";

    /// <summary>The state letter of a deleted service.</summary>
    public const string DeletedState = "D";

    /// <summary>The state letter of a domain that was transferred to another registrar.</summary>
    public const string TransferredState = "O";

    /// <summary>The date a service was created.</summary>
    public const string CreationDate = "creation_date";

    /// <summary>The date a service expires.</summary>
    public const string ExpirationDate = "expiration_date";

    /// <summary>Whether a name is a premium name.</summary>
    public const string IsPremium = "is_premium";

    /// <summary>The status of a transfer, of DNSSEC or of a renewal.</summary>
    public const string Status = "status";

    /// <summary>The status of a transfer that is under way.</summary>
    public const string PendingTransfer = "pendingTransfer";

    /// <summary>The status of a transfer whose bill waits for payment.</summary>
    public const string PendingPayment = "pendingPayment";

    /// <summary>The status of a transfer that waits for a confirmation.</summary>
    public const string PendingConfirmation = "pendingConfirmation";

    /// <summary>The status of a transfer whose authorization code is wrong.</summary>
    public const string AuthCodeError = "authinfoError";

    /// <summary>The status of a transfer the current registrar blocked.</summary>
    public const string ClientTransferProhibited = "clientTransferProhibited";

    /// <summary>The status of a transfer a status of the domain at the registry blocks.</summary>
    public const string TransferProhibited = "transferProhibited";

    /// <summary>The status of a transfer that failed for another reason.</summary>
    public const string TransferError = "transferError";

    /// <summary>The status of a domain that was transferred already; REG.RU spells it with one <c>r</c>.</summary>
    public const string AlreadyTransferred = "alreadyTransfered";

    /// <summary>The status of a transfer REG.RU cannot follow for the zone.</summary>
    public const string TransferNotAvailable = "notAvailable";

    /// <summary>The status word of a renewal that was paid.</summary>
    public const string RenewSuccess = "renew_success";

    /// <summary>The status word of a renewal that only opened a bill, because the balance was too small.</summary>
    public const string RenewBillOnly = "only_bill_created";

    /// <summary>The price of a premium name for one year, in the availability answer.</summary>
    public const string Price = "price";

    /// <summary>The number of the bill an order opened; an answer to an order has one.</summary>
    public const string BillId = "bill_id";

    /// <summary>The details of a service.</summary>
    public const string Details = "details";

    /// <summary>The nameservers of a domain.</summary>
    public const string Nss = "nss";

    /// <summary>The detailed answer of the registry to a change of a nameserver host.</summary>
    public const string Resp = "resp";

    /// <summary>The name of a nameserver in the list of the nameservers of a domain.</summary>
    public const string Ns = "ns";

    /// <summary>The address, or the list of addresses, of a nameserver that lives under its own domain.</summary>
    public const string Ip = "ip";

    /// <summary>The records of a zone.</summary>
    public const string Rrs = "rrs";

    /// <summary>The cache lifetimes of a zone.</summary>
    public const string Soa = "soa";

    /// <summary>The time to live inside the cache lifetimes of a zone.</summary>
    public const string Ttl = "ttl";

    /// <summary>The name of a record inside a zone.</summary>
    public const string Subname = "subname";

    /// <summary>The type of a record inside a zone.</summary>
    public const string Rectype = "rectype";

    /// <summary>The priority of a record inside a zone.</summary>
    public const string Prio = "prio";

    /// <summary>The content of a record inside a zone.</summary>
    public const string Content = "content";

    /// <summary>The results of the steps of a zone change.</summary>
    public const string ActionList = "action_list";

    /// <summary>The DNSSEC records of a domain.</summary>
    public const string Records = "records";

    /// <summary>The delegation signer record inside a DNSSEC record.</summary>
    public const string Ds = "DS";

    /// <summary>The DNSSEC status of a domain whose keys are in force.</summary>
    public const string DnssecEnabled = "enabled";

    /// <summary>The DNSSEC status of a domain without keys.</summary>
    public const string DnssecDisabled = "disabled";

    /// <summary>The DNSSEC status of a domain whose keys are being changed.</summary>
    public const string DnssecUpdating = "updating";

    /// <summary>The prices of every zone.</summary>
    public const string Prices = "prices";

    /// <summary>The price of a registration for one year.</summary>
    public const string RegPrice = "reg_price";

    /// <summary>The price of a renewal for one year.</summary>
    public const string RenewPrice = "renew_price";

    /// <summary>The shortest term of a registration in years.</summary>
    public const string RegMinPeriod = "reg_min_period";

    /// <summary>The longest term of a registration in years.</summary>
    public const string RegMaxPeriod = "reg_max_period";

    /// <summary>The proposed names of a suggestion read.</summary>
    public const string Suggestions = "suggestions";

    /// <summary>The name of a suggestion.</summary>
    public const string Name = "name";

    /// <summary>The zones a suggestion is free in.</summary>
    public const string AvailIn = "avail_in";

    /// <summary>The currency of an amount.</summary>
    public const string Currency = "currency";

    /// <summary>The prepaid amount of the balance.</summary>
    public const string Prepay = "prepay";

    /// <summary>The first name of the registrant of an international zone.</summary>
    public const string FirstName = "o_first_name";

    /// <summary>The last name of the registrant of an international zone.</summary>
    public const string LastName = "o_last_name";

    /// <summary>The organisation of the registrant of an international zone.</summary>
    public const string Company = "o_company";

    /// <summary>The e-mail of the registrant of an international zone.</summary>
    public const string Email = "o_email";

    /// <summary>The phone of the registrant of an international zone.</summary>
    public const string Phone = "o_phone";

    /// <summary>The street address of the registrant of an international zone.</summary>
    public const string Address = "o_addr";

    /// <summary>The city of the registrant of an international zone.</summary>
    public const string City = "o_city";

    /// <summary>The region of the registrant of an international zone.</summary>
    public const string Region = "o_state";

    /// <summary>The postal code of the registrant of an international zone.</summary>
    public const string Postcode = "o_postcode";

    /// <summary>The country of the registrant of an international zone.</summary>
    public const string CountryCode = "o_country_code";

    /// <summary>The full name of the person who holds a domain of a Russian zone, in Latin letters.</summary>
    public const string Person = "person";

    /// <summary>The name of the organisation that holds a domain of a Russian zone, in Latin letters.</summary>
    public const string Organization = "org";

    /// <summary>The e-mail of the holder of a domain of a Russian zone.</summary>
    public const string RussianEmail = "e_mail";

    /// <summary>The phone of the holder of a domain of a Russian zone.</summary>
    public const string RussianPhone = "phone";

    /// <summary>The postal address of the holder of a domain of a Russian zone.</summary>
    public const string PostalAddress = "p_addr";

    /// <summary>The city of the postal address of the holder of a domain of a Russian zone.</summary>
    public const string PostalCity = "p_addr_city";

    /// <summary>The country of the holder of a domain of a Russian zone.</summary>
    public const string Country = "country";
}
