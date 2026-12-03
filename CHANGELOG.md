# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.2.0]

### Changed

- Built on `Hostpanel.Sdk` 3.19.0 from nuget.org, pinned as `[3.19.0]`, and `sdkPackageVersion` in `plugin.json` names it.
- Asks for Hostpanel 0.12.0, the first host release that ships SDK 3.19.0.

## [1.1.1]

### Fixed

- Built on SDK 3.17.1 and asks for Hostpanel 0.10.0, the release line that ships the domain fields, instead of an unreleased 0.11.0.

## [1.1.0]

### Added

- The `domainFields` block of `plugin.json`, so a host built on SDK 3.17.0 can ask for the extra registrant fields and
  validate them before an order: for `.ru`, `.su` and `.рф` the Russian name, passport and birth date of a person, and the
  Russian name, INN (10 or 12 digits), legal address and city of an organisation, with `kpp` and `ogrn` optional; for `.us`
  the purpose and the category; for `.pro` the profession; for `.lv` and `.ro` the optional registration number, VAT
  number and type of the holder; for `.kz` the region, city and street of the server and the purpose; for `.jobs` the
  company website, industry, association membership, job title and administrative flag. The fields apply to a
  registration, a transfer and a change of contacts, and their texts are in English, Russian and Armenian.
- A test that keeps the declared fields and the attribute check of the plugin in step for every declared zone and holder.

### Changed

- The birth date arrives as `yyyy-MM-dd` and is sent to REG.RU as `DD.MM.YYYY`. A birth date that is not in the first
  format goes on unchanged.
- Built on SDK 3.17.0, so the plugin needs Hostpanel 0.11.0 or later.
- The zones `.сайт`, `.онлайн` and `.es`, which take fields for each role, stay undeclared and are refused as before.

## [1.0.0]

### Added

- The first release of the REG.RU registrar plugin, built on SDK 3.16.0 for Hostpanel 0.10.0 and later. It talks to
  REG.API 2 (`https://api.reg.ru/api/regru2`) with the login and the password of the account, as a form POST with the
  parameters as JSON.
- `IRegistrarOperationsPlugin`: the availability check (`domain/check`), registration (`domain/create`), incoming
  transfer (`domain/transfer`), renewal (`service/renew`), the check on a domain that is not live yet, nameservers,
  automatic renewal, WHOIS privacy of the Russian zones, contacts, DNS records and the price list.
- The optional interfaces `IRegistrarWhoisPlugin`, `IRegistrarDomainListPlugin`, `IRegistrarDnssecPlugin`,
  `IRegistrarSuggestionsPlugin`, `IRegistrarBalancePlugin` and `IRegistrarChildNameserversPlugin`, and `IPluginStatus`, so
  the Integrations page shows whether REG.RU accepts the saved settings and says apart a refused login, a server address
  that is not on the allow list of the account and an account REG.RU blocked.
- The cancelling of an incoming transfer with `domain/cancel_transfer`, which REG.RU lists for partner accounts; any other
  account is refused as access denied.
- Nameserver hosts under a domain of an international zone: creation with `domain/register_ns`, deletion with
  `domain/delete_ns` and a change of their addresses through the nameservers of the domain. A change of the nameservers
  keeps the addresses of a nameserver under the domain.
- Every status of an incoming transfer: a transfer that waits for payment or confirmation keeps the host polling, one that
  failed is refused with its reason (a wrong code, a block of the registrar or the registry, another error), and a wrong
  authorization code is replaced with `domain/set_new_authinfo` when the transfer is repeated with the right one.
- Every state of a service (`N`, `A`, `S`, `D`, `O`): a suspended domain is held, a deleted one or one moved to another
  registrar is not the account's, and the domain list holds only what the account holds.
- Premium names are reported with the price REG.RU states, and a name that REG.RU reserves or a zone it does not sell is
  told apart from a registered name.
- Every error code of the API reference is handled: an insufficient balance is the refusal for funds (also for a renewal
  that only opened a bill), a blocked account, an account without the right to the call and a missing identification
  through Gosuslugi are access denied, a failure of REG.RU or of the registry, a busy domain and a rate limit are thrown so
  the host retries, and the codes of a transfer, a name, a contact, a nameserver and a DNS record each have their reason.
- Contacts in the shapes REG.RU takes: the four ICANN roles of an international zone, the person or organisation of the
  zones `.ru`, `.su` and `.рф` (whose Russian details the host carries in the extended attributes), and the registry data of
  `.us`, `.pro`, `.lv`, `.ro`, `.сайт`, `.онлайн`, `.kz`, `.jobs` and `.es`.
- Settings `username`, `password` and `api_url` with a `connectionRole` each, and texts in English, Russian and Armenian.

### Not supported

- The authorization code of a domain, the registrar lock and the preparation of a transfer out: REG.API 2 has no function
  for them, so the plugin answers not supported and sends nothing.
- E-mail forwarding, the DNS management switch and the restore of a deleted domain: the API has no such function.
- Premium names are never ordered, because REG.RU registers one only when the order confirms its price and the host cannot.
- The Russian geographic zones (`.москва`, `.moscow`, `.дети`, `.tatar`, `.com.ru` and the other geodomains), `.com.ua`,
  `.kiev.ua` and `.tj` take registry data the plugin does not model; REG.RU answers the order for them.
