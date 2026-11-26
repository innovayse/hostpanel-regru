using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Fixtures;

/// <summary>
/// The contexts the tests send. Every account, name and contact is invented and cannot work anywhere.
/// </summary>
public static class RegRuSamples
{
    /// <summary>The address of the API the tests use; the stand-in answers whatever it is.</summary>
    public const string ApiUrl = "https://api.reg.ru.test/api/regru2";

    /// <summary>The international domain the tests work with.</summary>
    public const string DomainName = "example.com";

    /// <summary>The Russian zone domain the tests work with.</summary>
    public const string RussianDomainName = "example.ru";

    /// <summary>The authorization code of the sample transfer. Invented.</summary>
    public const string AuthCode = "auth-secret-5521";

    /// <summary>The e-mail address of the sample contact. Invented.</summary>
    public const string ContactEmail = "ani@example.test";

    /// <summary>Gets the international domain the registrar holds.</summary>
    public static RegistrarDomain Domain { get; } = new(DomainName, DomainName);

    /// <summary>Gets the Russian zone domain the registrar holds.</summary>
    public static RegistrarDomain RussianDomain { get; } = new(RussianDomainName, RussianDomainName);

    /// <summary>Gets a complete registrant contact.</summary>
    public static RegistrarContact Contact { get; } = new(
        "Ani",
        "Hakobyan",
        null,
        ContactEmail,
        "+374.10123456",
        "1 Main St",
        null,
        "Yerevan",
        "Yerevan",
        "0010",
        "AM");

    /// <summary>Gets the attributes a Russian zone asks of a person, the birth date as the host sends it. Invented.</summary>
    public static IReadOnlyDictionary<string, string> PersonAttributes { get; } = new Dictionary<string, string>
    {
        ["person_r"] = "Акопян Ани Арамовна",
        ["passport"] = "34 02 651241 выдан отделением 30.01.2011",
        ["birth_date"] = "1980-11-07",
    };

    /// <summary>Builds the account the stand-in accepts: the login and the password.</summary>
    /// <returns>The connection.</returns>
    public static RegistrarConnection Connection()
    {
        return Account(StubRegRuServer.Username, StubRegRuServer.Password);
    }

    /// <summary>Builds an account with the given login and password.</summary>
    /// <param name="username">The login.</param>
    /// <param name="password">The password.</param>
    /// <returns>The connection.</returns>
    public static RegistrarConnection Account(string? username, string? password)
    {
        return new RegistrarConnection(username, password, ApiUrl, null, false);
    }

    /// <summary>Builds a context that identifies the sample international domain.</summary>
    /// <param name="name">The name; the sample international domain when omitted.</param>
    /// <returns>The context.</returns>
    public static RegistrarDomainContext DomainContext(string name = DomainName)
    {
        return new RegistrarDomainContext(Connection(), new RegistrarDomain(name, name));
    }

    /// <summary>Builds a registration of the sample international domain.</summary>
    /// <param name="privacy">Whether WHOIS privacy is asked for.</param>
    /// <param name="autoRenew">Whether the automatic renewal at REG.RU is asked for.</param>
    /// <returns>The context.</returns>
    public static RegistrarRegisterContext Register(bool privacy = false, bool autoRenew = false)
    {
        return new RegistrarRegisterContext(
            Connection(),
            DomainName,
            1,
            privacy,
            autoRenew,
            ["ns1.example.test", "ns2.example.test"],
            Contact);
    }

    /// <summary>Builds a registration of the sample Russian zone domain for a person.</summary>
    /// <param name="privacy">Whether WHOIS privacy is asked for.</param>
    /// <returns>The context.</returns>
    public static RegistrarRegisterContext RegisterRussian(bool privacy = false)
    {
        return new RegistrarRegisterContext(
            Connection(),
            RussianDomainName,
            1,
            privacy,
            false,
            [],
            Contact with { Country = "RU" })
        {
            ExtendedAttributes = PersonAttributes,
        };
    }

    /// <summary>Builds a transfer of the sample international domain.</summary>
    /// <returns>The context.</returns>
    public static RegistrarTransferContext Transfer()
    {
        return new RegistrarTransferContext(Connection(), DomainName, AuthCode, false, Contact);
    }

    /// <summary>Builds a renewal of the sample international domain.</summary>
    /// <param name="years">The term in years.</param>
    /// <param name="held">The expiry the host held, or <see langword="null"/> when it holds none.</param>
    /// <returns>The context.</returns>
    public static RegistrarRenewContext Renew(int years, DateTimeOffset? held)
    {
        return new RegistrarRenewContext(Connection(), Domain, years, held);
    }

    /// <summary>Builds a switch change of the sample international domain.</summary>
    /// <param name="enabled">The wanted state.</param>
    /// <param name="domain">The domain; the sample international domain when omitted.</param>
    /// <returns>The context.</returns>
    public static RegistrarFlagContext Flag(bool enabled, RegistrarDomain? domain = null)
    {
        return new RegistrarFlagContext(Connection(), domain ?? Domain, enabled);
    }

    /// <summary>Builds a DNS record of the host.</summary>
    /// <param name="type">The type.</param>
    /// <param name="host">The host name.</param>
    /// <param name="value">The value.</param>
    /// <param name="priority">The priority, or <see langword="null"/>.</param>
    /// <returns>The record.</returns>
    public static RegistrarDnsRecord Record(
        RegistrarDnsRecordType type,
        string host,
        string value,
        int? priority = null)
    {
        return new RegistrarDnsRecord(null, type, host, value, 300, priority);
    }
}
