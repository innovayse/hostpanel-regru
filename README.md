# Hostpanel REG.RU plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/) |
[REG.RU on the plugin marketplace](https://plugins-hostpanel.innovayse.com/plugins/regru) |
[Discord](https://discord.gg/NfqTkyTgD)

Owned and published by Innovayse. The domain registrar [REG.RU](https://www.reg.ru) for
[Hostpanel](https://github.com/innovayse/hostpanel), as an installable registrar plugin. It talks to REG.API 2 and is
built only against the published [`Hostpanel.Sdk`](https://www.nuget.org/packages/Hostpanel.Sdk) package (pinned to 3.17.1);
it does not reference the host. The plugin licence is the one of the host (`AGPL-3.0-or-later`).

## What it does

The plugin implements `IRegistrarOperationsPlugin`, `IRegistrarWhoisPlugin`, `IRegistrarDomainListPlugin`,
`IRegistrarDnssecPlugin`, `IRegistrarSuggestionsPlugin`, `IRegistrarBalancePlugin` and `IRegistrarChildNameserversPlugin`
of the SDK and lists the capabilities `registrarOperations`, `registrarWhois`, `registrarDomainList`, `registrarDnssec`,
`registrarSuggestions`, `registrarBalance` and `registrarChildNameservers`. It also implements `IPluginStatus`, so the
Integrations page shows whether REG.RU accepts the saved settings.

REG.API 2 is a set of functions. Each is a `POST` to `https://api.reg.ru/api/regru2/<function>` with a form body: the
fields `username`, `password`, `input_format=json`, `output_format=json` and `input_data`, the parameters as one JSON
text. The answer is JSON, `{"result": "success" | "error", "answer": ..., "error_code": ...}`, with HTTP status 200 in every
case the API itself answered. A function that works on a list of domains answers a result for each domain inside its
answer; the plugin always names one domain.

| Operation | How |
|---|---|
| `CheckAvailabilityAsync` | `domain/check`. The result `Available` is a free name. The code `DOMAIN_ALREADY_EXISTS` is a registered name (`Registered`), `DOMAIN_BAD_NAME`, `DOMAIN_STOP_LIST`, `DOMAIN_STOP_PATTERN` and `FREE_DATE_IN_FUTURE` a name the registry reserves (`Reserved`), `DOMAIN_BAD_TLD`, `TLD_DISABLED` and `UNAVAILABLE_DOMAIN_ZONE` a zone REG.RU does not sell (`TldNotSupported`), and the naming rule codes (`INVALID_DOMAIN_NAME_FORMAT`, `DOMAIN_INVALID_LENGTH`, `HAVE_MIXED_CODETABLES` and the others) a name that is not valid (`InvalidName`). A premium name is reported as not available with the reason `Premium` and the price REG.RU states (`price` and `renew_price`, `RUR` written `RUB`), because the plugin never orders one: REG.RU registers a premium name only when the order carries `reg_premium=1`, and the host has no way to confirm the price. A check REG.RU could not run (`CONNECTION_FAILED`) throws instead of reading the name as taken. |
| `RegisterAsync` | `domain/create`, paid from the prepaid balance (the plugin sends no `pay_type` and never `ok_if_no_money`, so REG.RU never opens a bill for later; a balance that is too small is `InsufficientFunds`). The account is read first, so a repeat finds the domain and buys nothing. A registration with no nameservers is delegated to `ns1.reg.ru` and `ns2.reg.ru`, because the international zones refuse an order with none; a nameserver REG.RU does not know is refused as `NameserverInvalid` (`INVALID_NSS`). WHOIS privacy and the automatic renewal are set after the purchase when asked for. |
| `TransferAsync` | `domain/transfer` with the authorization code in `authinfo`. A repeat finds the transfer in `domain/get_transfer_status` and answers already applied. A transfer whose code REG.RU found wrong (`authinfoError`) takes the new code of the repeat through `domain/set_new_authinfo`, which REG.RU accepts only before it has asked the registry; nothing is bought again. The order always keeps polling. |
| `RenewAsync` | `service/renew`, one year or more, paid from the prepaid balance. The answer states no expiry, so a repeat is told apart by the expiry the account lists, compared as calendar days against the one the host held. A balance that is too small is `InsufficientFunds`, both as the error `NOT_ENOUGH_MONEY` and as the status `only_bill_created`. |
| `CheckDomainActiveAsync` | `service/get_info`: the order is live when its state is `A` (active) or `S` (suspended, the domain is held but off delegation). `N` (not registered yet) keeps polling. `D` (deleted) and `O` (moved to another registrar) are not the account's, so the domain is not found. A name that is not live is asked about its transfer (`domain/get_transfer_status`): `pendingTransfer`, `pendingPayment`, `pendingConfirmation` and `notAvailable` keep polling; `authinfoError` is refused as `EppCodeInvalid`, `clientTransferProhibited` and `transferProhibited` as `TransferNotAllowed`, `transferError` as `Other`. |
| `SetNameserversAsync` | `domain/update_nss` with `ns0` to `ns3`; one to four nameservers, none blank. A nameserver under the domain itself keeps the addresses `domain/get_nss` lists for it, because the registry refuses such a nameserver without them. |
| `CancelTransferAsync` | `domain/cancel_transfer`, which the API reference lists for partner accounts only, without a description of its fields: it takes the domain like every function. Any other account is refused as `AccessDenied` (`RESELLER_AUTH_FAILED`). A domain the account already holds and a transfer REG.RU reports as done are refused as `TransferNotAllowed`. REG.RU forgets a cancelled transfer, so a repeat finds none and answers not found. |
| `CreateChildNameserverAsync`, `UpdateChildNameserverAsync`, `DeleteChildNameserverAsync` | International zones only (`.ru`, `.su` and `.рф` answer not supported). `domain/register_ns` and `domain/delete_ns`, and for a change `domain/update_nss` with the addresses (`ns0ip` and so on). See Nameserver hosts below. |
| `SetAutoRenewAsync` | `service/set_autorenew_flag`. |
| `SetWhoisPrivacyAsync` | `domain/update_private_person_flag`. REG.RU has this switch for the Russian zones (`.ru`, `.su`, `.рф`) and for a person only; every other domain answers not supported without a request. |
| `GetContactAsync`, `SetContactAsync` | `service/get_details` and `domain/update_contacts`. See Contacts below. |
| `GetDnsRecordsAsync`, `AddDnsRecordAsync`, `UpdateDnsRecordAsync`, `DeleteDnsRecordAsync` | `zone/get_resource_records` and `zone/update_records`. See DNS below. |
| `GetTldPricingAsync` | `domain/get_prices` in `RUR`, written to the host as `RUB`. See Prices below. |
| `GetWhoisAsync` | The registrant of `service/get_details` and the dates of `service/get_info`. A domain listed without its dates throws. |
| `ListDomainsAsync` | `service/get_list` with `servtype=domain`. The reference documents no paging parameter and answers the whole account in one answer, so the list is one page with no next cursor, which is complete. Only the services the account holds are listed: state `A` and `S`; `N` (not registered yet), `D` and `O` are left out. The registrar reference of a listed domain is its name. A cursor is refused as `Other`. |
| `GetDnssecAsync`, `SetDnssecAsync` | `dnssec/get_status`, `dnssec/get_records`, `dnssec/add_keys` and `dnssec/disable`. See DNSSEC below. |
| `GetSuggestionsAsync` | `domain/get_suggest`: each proposed name with each zone it is free in, in lower case and ASCII, at most the limit of the host, a name that is no valid domain name left out. |
| `GetBalanceAsync` | `user/get_balance`: the prepaid amount in `RUB`. |
| `TestConnectionAsync`, `GetStatusAsync` | The function `nop`. Not configured, refused login or password, refused server address and unreachable are answers, not exceptions. |
| `GetEppCodeAsync`, `SetRegistrarLockAsync`, `InitiateOutgoingTransferAsync` | Not supported: REG.API 2 has no function that reads the authorization code of a domain, none that sets the transfer lock and none that prepares a transfer out. The customer does these in the REG.RU panel. |

The plugin does not implement `IRegistrarEmailForwardingPlugin`, `IRegistrarDnsManagementPlugin` or
`IRegistrarRestorePlugin`; the host treats each as not supported, and the reasons are these. The API has no e-mail
forwarding (its forwarding is web forwarding, `zone/tune_forwarding`, which is not mail). It has no switch of DNS hosting:
a zone is hosted exactly while the domain uses `ns1.reg.ru` and `ns2.reg.ru`, which is a change of the nameservers. It has
no restore of a deleted domain: `domain/get_tld_info` states a `restoration_grace_period`, but there is no function to use
it, and a domain that is past its expiry but inside the renewal grace period is renewed with `service/renew`, which
`RenewAsync` already does.

## Install

1. Download `regru-<version>.zip` and its `.sha256` file from the plugin page on the
   [plugin marketplace](https://plugins-hostpanel.innovayse.com/plugins/regru). The signing key id and its public key are
   published with the download. Check the download first: `sha256sum -c regru-<version>.zip.sha256`.
2. Make the server trust that key. Add the public key under `PluginSigning:OperatorKeys`, then restart:

   ```text
   PluginSigning__OperatorKeys__0__KeyId=<key id published with the download>
   PluginSigning__OperatorKeys__0__PublicKey=<public key published with the download>
   ```

3. In the admin panel open **Plugins**, upload the zip, then restart the server from the banner.
4. In the REG.RU account open the API settings and add the public IP address the Hostpanel server calls from to the
   allowed addresses. REG.RU refuses every API call from an address that is not on that list, and with no address there it
   accepts none. When the calls go through a proxy (the `api_url` setting), the address to add is the one of the proxy.
   Integrations shows a refused address in its own sentence, apart from a wrong login or password.
5. Open **Integrations**, find REG.RU, fill in the settings and enable it.

### Settings

| Key | Type | Required | Meaning |
|---|---|---|---|
| `username` | text | yes | The login of the REG.RU account. |
| `password` | secret | yes | The password of the account, or the separate API password if one is set in the API settings. It is stored encrypted. |
| `api_url` | url | no | The address of the API. Empty means `https://api.reg.ru/api/regru2`. Only `https` addresses with no embedded login are accepted, because the password travels to it. It is how a call is routed through a proxy with an address REG.RU allows. |

The host builds `RegistrarConnection` from these settings by the `connectionRole` each declares in `plugin.json`:
`username` is the `accountName`, `password` the `apiKey` and `api_url` the `apiUrl`. There is no test mode setting: a real
account has no mode in which nothing is bought. The public test account of REG.RU (`test` / `test`) validates calls and
changes nothing, but it is not a mode of an account, so the plugin offers no setting for it.

**Allowed addresses.** REG.RU refuses an API call from any address that is not in the API settings of the account
(`ACCESS_DENIED_FROM_IP`). The status says so in its own sentence, apart from a wrong login or password. A call is also
limited to 1200 an hour for one address and for one account (`IP_EXCEEDED_ALLOWED_CONNECTION_RATE` and
`ACCOUNT_EXCEEDED_ALLOWED_CONNECTION_RATE`); the plugin throws on it and the host retries.

## Behaviour the contract fixes

- **No state in the plugin.** REG.RU takes the login and the password with every request, so there is no session and no
  token to keep. The plugin does not take the `IPluginStore`.
- **Outcomes, not exceptions.** A refusal, a domain the account does not hold and an operation REG.RU does not have are
  outcomes. The plugin throws only when it does not know what happened: a rate limit, an internal error
  (`INTERNAL_API_ERROR`), a server error status, a timeout, a body that is not the API, or a purchase answer that proves
  nothing. The exceptions are `RegRuUnavailableException` and `RegRuUnexpectedReplyException`, each with a fixed phrase and
  a kind. The exception of the transport is never kept, because its text can name the address that was called.
- **The text of REG.RU is never read.** Only the error code and the shape of the answer decide. The `error_text` of REG.RU
  can carry a domain or a contact detail, so it is never returned, logged or put in an exception.
- **A retry never buys twice.** Register and transfer ask the account first, and again after a refusal. A renewal compares
  the listed expiry with the one the host held, and does so again after a refusal. A renewal the host sends without an
  expiry is renewed at once, because there is nothing to compare, so only a host that sends the expiry it held is protected
  against a repeated charge.
- **A renewal needs an expiry to compare.** When the host holds an expiry but REG.RU lists the domain without one, nothing
  is bought and the renewal is refused as `Other`.
- **Payment.** Every order is paid from the prepaid balance, and a balance that is too small is the refusal
  `InsufficientFunds`: for a registration or a transfer REG.RU answers `NOT_ENOUGH_MONEY`, for a renewal either that or the
  status `only_bill_created` (REG.RU opened a bill and did not pay it). A renewal with another status that is not
  `renew_success` throws, and a registration or transfer whose answer names no bill throws.
- **Switches on a registration.** The registration call has no field for WHOIS privacy or the automatic renewal, so they
  are set after the purchase. When REG.RU does not take the change, for example while the new domain is still being
  registered, the call throws, and the host's repeat finds the domain, buys nothing and sets the switch. The automatic
  renewal at REG.RU is switched on only when the registration asks for it (`RegistrarRegisterContext.AutoRenew`).
- **WHOIS privacy on a transfer or an international zone is refused, not dropped.** Nothing is sent, and the refusal is
  `Other`.
- **Names are written in one form.** A name is trimmed, in lower case, and every label is converted to ASCII
  (`пример.рф` becomes `xn--e1afmkfd.xn--p1ai`), after the label rules. REG.RU takes the `xn--` form and lists it back.
- **Secrets and personal data.** The login, the password, the authorization code and the contacts never appear in a log
  line, a result, a `ToString`, an exception message or an address. The password is sent only in the body of a call to an
  `https` address without an embedded login. Logs carry the name of the function and the status number only.
- **Redirects.** The plugin rejects an answer that came from another host, scheme or port, but by then the request has
  already been sent. The transport of the host must not follow redirects.

### Contacts

An **international zone** takes four role blocks: owner `o_`, administrator `a_`, technical `t_` and billing `b_`, each with
the fields `company`, `first_name`, `last_name`, `email`, `phone`, `addr`, `city`, `state`, `postcode` and `country_code`.
REG.RU requires a company for every role. For a person the plugin writes `Private Person`, the value REG.RU gives for an
individual in its own examples, and reads that value back as no organisation. A role the host has no contact for takes the
registrant. A field with no value is left out, so REG.RU names what is missing (`INVALID_CONTACTS` is `ContactInvalid`).

The fields below are declared in the `domainFields` block of `plugin.json`, with texts in English, Russian and Armenian, so the
host (0.10.0 and later) can ask for them in the order and contact forms and validate them with the SDK rules before it
calls the plugin. Each set applies to a registration, a transfer and a change of contacts. The keys are the names of
REG.API, passed back unchanged in `ExtendedAttributes`. `plugin.json` and the check of the plugin
(`RegRuExtendedAttributes`) are kept in step by `PluginDomainFieldsTests`.

A **Russian zone** (`.ru`, `.su`, `.рф`) takes one holder, a person or an organisation. The plugin sends the Latin name, the
postal address with its city, the phone, the e-mail and the country from the SDK contact, and the Russian details the host
carries in `ExtendedAttributes`, under the names REG.RU gives them:

| Holder | Required | Optional |
|---|---|---|
| Person (the contact has no organisation) | `person_r` (the full name in Russian), `passport` (with the date and place of issue), `birth_date` (a date field: the host sends `yyyy-MM-dd`, the plugin sends `DD.MM.YYYY` to REG.RU) | none |
| Organisation (the contact has an organisation) | `org_r`, `code` (INN, 10 or 12 digits), `address_r` (it starts with the postal code), `address_r_city` | `kpp`, `ogrn` |

A missing required attribute is refused as `ContactInvalid` and an attribute with no field as `Other`, in both cases before
anything is sent. The administrative, technical and billing contacts of a Russian zone are not sent, because REG.RU has no
such roles there.

An **international zone with registry data** takes it in the same `ExtendedAttributes`, under the names REG.RU gives them,
and the plugin writes them into the contacts of the order next to the four roles. Every other international zone takes none,
and an attribute it has no field for is refused as `Other`.

| Zone | Required | Optional |
|---|---|---|
| `.us` | `RselnexusAppPurpose` (`P1` to `P5`), `RselnexusCategory` (`C11`, `C12`, `C21`, `C31`, `C32`) | none |
| `.pro` | `pro_profession` | none |
| `.lv`, `.ro` | none | `idnumber`, `vatid`, `registrant_type` (`individual` or `organization`) |
| `.сайт` (`xn--80aswg`), `.онлайн` (`xn--80asehdb`) (not declared, refused) | `first_name_r`, `last_name_r`, `company_r`, `city_r`, `addr_r` for each role, written `o_first_name_r`, `a_first_name_r`, `t_first_name_r`, `b_first_name_r` and so on, Cyrillic only | none |
| `.kz` and every zone under it (`com.kz`, `org.kz`) | `srvloc_state`, `srvloc_city`, `srvloc_street` (the address of the server), `reg_purpose` | none |
| `.jobs` | `company_url`, `ind_classification`, `hra_name`, `job_title`, `admin_type` | none |
| `.es` (not declared, refused) | `es_form_juridica`, `es_identificacion`, `es_tipo_identificacion` for each role, written `o_es_form_juridica` and so on | none |

Not modelled, so REG.RU decides: the Russian geographic and legacy zones (`.москва`, `.moscow`, `.дети`, `.tatar`, `.ru.net`,
`.com.ru`, `.msk.ru`, `.spb.ru` and the other geodomains), whose order takes `*_ru` and passport fields of its own, the zones
`com.ua` and `kiev.ua`, which use only two of the four roles, and `.tj`, which the reference says is not available through
the API. An order for one of them is sent with the four roles and no attribute, and the answer of REG.RU is the refusal.
The mobile phone `pp.ua` asks for is the phone of the contact.

### DNS

REG.RU hosts a zone only for a domain that uses its nameservers (`ns1.reg.ru` and `ns2.reg.ru`); for any other domain the
read is refused as `Other` and a change as `DnsRecordInvalid`. A change reads the zone, finds the record by type, host, value
and, for MX and SRV, priority, and sends its steps in one `zone/update_records` request, which runs them in order: an update
is `remove_record` then the add step of the new record, so a repeat answers already applied. The add steps are `add_alias` (A),
`add_aaaa`, `add_cname`, `add_mx`, `add_txt`, `add_ns`, `add_srv` and `add_caa`.

- REG.RU keeps **one time to live for the whole zone**. A read states that value on every record and a write ignores the time
  to live of the host. A change of only the time to live changes nothing, so it answers already applied.
- An SRV record's value is `weight port target`, with its host as the service (`_sip._udp`), and a CAA record's value is
  `flags tag value`, the order of their DNS presentation. A value that does not split into its parts is refused as
  `DnsRecordInvalid`.
- A record of a type the host has no value for is not listed. A record of a listed type that cannot be read stops the read.

### DNSSEC

A domain that uses the nameservers of REG.RU has its keys managed there: `GetDnssecAsync` reads them (`dnssec/get_status`,
then `dnssec/get_records` when the status is `enabled`; a status `updating` throws), and a set cannot be written to it,
which REG.RU answers with `DOMAIN_USES_REGRU_NSS` and the plugin refuses as `NameserverInvalid`. For any other domain
`SetDnssecAsync` passes the complete set as delegation signer lines (`dnssec/add_keys`), and an empty set turns DNSSEC off
(`dnssec/disable`). A set that is already in place answers already applied, and a record that cannot be read throws, because
a record left out would read as DNSSEC being off.

### Prices

`domain/get_prices` states, per zone, a registration price and a renewal price per year, in roubles (`RUR`, written `RUB` to
the host, which expects ISO 4217), with the shortest and longest term. The plugin lists a zone with a one year price pair it
can read and a term that includes one year, as `Register`, `Renew` and `Transfer` for one year. The list states **no price for
a transfer**; REG.RU adds a year to a domain it takes over, so the plugin reports the one year renewal price for it. A zone
that cannot be sold for one year, a price that cannot be read and the keys that price internationalised names apart from the
zone are left out. The zone is lower case without a leading dot, in ASCII (`xn--p1ai`).

### Nameserver hosts

REG.RU lists a nameserver host and its addresses only while the domain delegates to it (`domain/get_nss`), so the three
operations work from that list:

- **Create** registers the host with `domain/register_ns`, its addresses as one comma separated `ns0ip`, after the host name
  was checked to be a name under the domain and every address to be an IPv4 or IPv6 address. A host the domain already
  delegates to with exactly these addresses is already applied and nothing is sent. A repeat of a creation cannot see a host
  the domain does not use; the refusal of a parameter (`PARAMETER_INCORRECT`) that follows is read as the registry saying the
  host exists, and answers already applied.
- **Update** replaces the addresses through the nameservers of the domain: it reads them, puts the new addresses on the host
  and writes the same list with `domain/update_nss`. A host the domain does not use cannot be read, so it is not found.
- **Delete** removes the host with `domain/delete_ns`, one call per address REG.RU lists for it, or one call without an
  address for a host the domain does not use. The registry refuses to delete a host a domain still delegates to. A repeat
  meets the same refusal of a parameter and answers already applied.

## Refusals

Every error code of the API reference is handled on purpose (`RegRuErrorsTests` keeps the list). The code is the only thing
read.

| Code | Answer |
|---|---|
| `NOT_ENOUGH_MONEY`, status `only_bill_created` | refusal `InsufficientFunds` |
| `PASSWORD_AUTH_FAILED`, `NO_USERNAME`, `NO_AUTH`, `USER_AUTHENTICATION_FAILED`, `MORE_THAN_ONE_ACCOUNT_WITH_THE_SAME_EMAIL`, `ACCESS_DENIED_FROM_IP` | refusal `AccessDenied`; the status tells a refused login from a refused address |
| `ACCESS_DENIED`, `ACCOUNT_BLOCKED`, `PURCHASES_DISABLED`, `RESELLER_AUTH_FAILED`, `ESIA_IDENTIFICATION_REQUIRED` | refusal `AccessDenied`; the status says the account may not use the API |
| `DOMAIN_PROTECTION`, `NOT_ALLOWED_ORDER_BY_API`, `SERVICE_OPERATIONS_DISABLED`, `DOMAIN_IS_NOT_VERIFIED` | refusal `AccessDenied` |
| `AUTHINFO_NOT_FOUND`, `INVALID_AUTHINFO` | refusal `EppCodeInvalid` |
| `DOMAIN_TOO_YOUNG`, `DOMAIN_CLIENT_TRANSFER_PROHIBITED`, `DOMAIN_TRANSFER_PROHIBITED_UNKNOWN`, `DOMAIN_REGISTERED_VIA_DIRECTI`, `DOMAIN_EXPIRED` | refusal `TransferNotAllowed` on a transfer |
| `INVALID_CONTACTS`, `CONTACTS_NOT_FOUND` (not in the reference, seen on the test account), `PERSON_IS_NOT_COUNTRY_RESIDENT` | refusal `ContactInvalid` |
| `INVALID_NSS`, `DOMAIN_USES_REGRU_NSS` | refusal `NameserverInvalid` |
| `DOMAIN_BAD_TLD`, `TLD_DISABLED`, `UNAVAILABLE_DOMAIN_ZONE`, `INVALID_DOMAIN_NAME`, `INVALID_DOMAIN_NAME_FORMAT`, `NO_DOMAIN` | refusal `TldNotSupported` on an order |
| `DOMAIN_ALREADY_EXISTS`, `DOMAIN_BAD_NAME`, `DOMAIN_STOP_LIST`, `DOMAIN_STOP_PATTERN`, `FREE_DATE_IN_FUTURE`, the naming rule codes | refusal `DomainUnavailable` on a registration |
| `DOMAIN_NOT_FOUND`, `SERVICE_NOT_FOUND`, `SERVICE_ID_NOT_FOUND` | not found |
| `IP_EXCEEDED_ALLOWED_CONNECTION_RATE`, `ACCOUNT_EXCEEDED_ALLOWED_CONNECTION_RATE`, `BILLING_LOCK` | thrown (rate limited), the host retries |
| `INTERNAL_API_ERROR`, `INTERNAL_ERROR`, `SERVICE_UNAVAILABLE`, `CONNECTION_FAILED`, `CANT_GET_INFO_FROM_REGISTRY`, `DOMAIN_ORDER_LOCKED`, `DNSSEC_UPDATING_IN_PROGRESS` | thrown (server error), the host retries |
| `NO_SUCH_COMMAND`, `HTTPS_ONLY`, `ONLY_POST_ALLOWED`, `QUERY_PARAMS_DISALLOWED` | thrown: the request is wrong, which is a fault of the plugin |
| the others (an existing unpaid order, a parameter the API rejects, and so on) | refusal `Other`, or the reason that fits the thing changed |

## Open questions

These could not be verified with the public test account of REG.RU, which validates calls and changes nothing, and are
open until a live account shows them.

1. **The authorization code, the registrar lock and the transfer out.** The reference has no function for them. They answer
   not supported, and the customer uses the REG.RU panel.
2. **`domain/cancel_transfer`.** The reference lists it for partner accounts and gives no field description. The plugin calls
   it with the domain like every function, and the test account accepts that. An account that is not a partner is refused as
   `AccessDenied`, and a live partner account is where the reply to a repeat is known.
3. **The addresses of a nameserver host.** `domain/get_nss` states that it adds the address of a nameserver under the domain
   but shows no example; the plugin reads it from the member `ip` as a text, a comma separated text or an array. Whether
   `domain/register_ns` takes several addresses as one comma separated `ns0ip`, and which code it answers for a host that
   exists or does not, is not documented. A host that is not delegated cannot be listed at all.
4. **The service states.** The letters `N`, `A`, `S`, `D` and `O` are read as the reference states them; the test account
   only returns `A`.
5. **The details of a service on a live account** (`service/get_details`). The shape of the test account is read: the owner
   fields `o_*` for an international zone, and `person`, `org`, `e_mail`, `phone`, `p_addr`, `country` for a Russian one.
6. **SRV and CAA content.** The way REG.RU lists the content of these records is assumed to be the one the plugin writes.
7. **`domain/update_private_person_flag` and `domain/update_contacts`.** The test account answers both with
   `INTERNAL_API_ERROR` and HTTP 503, so their parameters follow the documentation only. REG.RU asks a legal entity for its
   `kpp`; the plugin leaves that to REG.RU, which a sole proprietor does not need.
8. **Prices.** The one year reading of `reg_price` and `renew_price`, and a transfer costing the renewal price, follow the
   public price list and the terms of REG.RU, not a live order. The function `domain/check` is listed for partner accounts;
   a customer account may be refused it as `AccessDenied`.
9. **Registry data of the zone families.** The plugin declares the fields in `domainFields` (see Contacts) and the host
   collects them and puts them in `ExtendedAttributes`. The plugin checks only that the required ones are present and that
   no other is sent; REG.RU checks the values, apart from what the host's rules on a declared field already check (the
   format of the INN, the date format, the allowed options). The per-role zones (`.сайт`, `.онлайн`, `.es`) are not
   declared, so the host asks for nothing there and the order is refused. A geographic Russian zone or a second level
   zone such as `.com.ru` or `.co.us` is covered by the declared suffix (`ru`, `us`), so a host asks for its fields,
   and the plugin then refuses the order, because REG.RU takes other fields there.
10. **Identification through Gosuslugi.** From 1 September 2026 REG.RU refuses operations with `.ru`, `.su` and `.рф`
    domains until the holder is identified (`ESIA_IDENTIFICATION_REQUIRED`). The plugin answers that as `AccessDenied`; the
    identification is made in the REG.RU account.

## Brand assets

The REG.RU name and mark belong to their owner and are used here only to identify the integration, unaltered.
`assets/icon.png` is the official favicon mark of reg.ru, the 48 by 48 frame of
`https://showcase-static.reg.ru/_nuxt/static/favicon.CfRoFjU7.ico?v=2026`, which `https://www.reg.ru` links as its icon.
No larger official square mark was available, so the mark is not enlarged for the icon. The cover and the screenshots in
`screenshots/` show the same mark at a larger size on a white card; their editable sources are in `design/`.

## Security

- The login, the password, the authorization code and the contacts are never written to a log, a result, an exception
  message, a `ToString` or an address.
- The text of REG.RU is never read to decide an outcome, and never returned or logged. Only the error code and the shape of
  the answer decide.
- A request that fails before any answer, or while the body is read, is rethrown as a `RegRuUnavailableException` with a fixed
  phrase. The exception of the transport, which can carry the address that was called, is not kept as an inner exception.
- Report vulnerabilities privately to Innovayse; do not open a public issue with credentials in it.

## Develop

Needs the .NET 8 SDK and nothing else: no Hostpanel checkout, no running host and no network access to REG.RU. REG.RU is
replaced by a stand-in at the HTTP boundary in the tests, which keeps the domains of an invented account so a repeat meets
the state the first call left. The checks of the SDK's `RegistrarContract` run against it.

```bash
dotnet build -c Release
dotnet test -c Release --no-build
```

Layout:

```text
src/Innovayse.Hostpanel.Plugins.RegRu/         the plugin project: Domain, Application, Infrastructure
tests/Innovayse.Hostpanel.Plugins.RegRu.Tests/ tests that mirror the layers, plus the architecture test
plugin.json                                    manifest version 2
assets/icon.png                                the plugin icon named by "icon" in plugin.json
screenshots/regru-cover.webp                   the cover image the marketplace shows, shipped in the package
design/                                        the editable SVG sources of the cover and the screenshots (not packaged)
scripts/package.sh                             stages the folder that is signed and zipped
rules/                                         the house rules, read them before a change
.github/workflows/                             ci.yml and release.yml
```

Dependencies point inward only. See [CONTRIBUTING.md](CONTRIBUTING.md) and [rules/README.md](rules/README.md).

## Signing and release

1. Bump `version` in `plugin.json` and `Version` in the project (a test fails when they differ) and add a `CHANGELOG.md`
   section headed `## [X.Y.Z]` with at least 10 characters of notes.
2. Merge, then push a tag `v<version>` that equals the manifest version.
3. `release.yml` builds and tests without any secret, then a job in the protected `release` environment signs the staged
   folder and attaches the signed zip and its checksum to a GitHub release. The `publish` job uploads that zip to the plugin
   marketplace under the plugin id `regru`.

The signing tool is checked out from the public Hostpanel repository at the commit held in the repository variable
`HOSTPANEL_SIGNER_REF`. One-time setup of the repository: the `release` environment (restricted to `v*` tags, with a
reviewer), its secrets `PLUGIN_SIGNING_KEY`, `PLUGIN_SIGNING_KEY_ID` and `HOSTPANEL_PLUGINS_API_KEY`, and the variables
`HOSTPANEL_SIGNER_REF` and `HOSTPANEL_PLUGINS_API_URL`. The plugin id `regru` must be reserved under the official publisher in
the marketplace before the first release.

## Licence

GNU Affero General Public License v3.0 or any later version (`AGPL-3.0-or-later`), the same licence as Hostpanel. See
[LICENSE](LICENSE) and [NOTICE](NOTICE).
