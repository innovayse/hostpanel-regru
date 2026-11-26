namespace Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;

/// <summary>
/// What a check of the saved account found. It tells more than the host's connection outcome, because the status the
/// administrator sees says whether the login or the address of the server was refused. The values start at 1 and 0 is
/// not valid.
/// </summary>
public enum RegRuConnectionState
{
    /// <summary>REG.RU accepted the account.</summary>
    Connected = 1,

    /// <summary>The login or the password is not saved, or the saved address is not an https address.</summary>
    NotConfigured = 2,

    /// <summary>REG.RU refused the login or the password.</summary>
    CredentialRefused = 3,

    /// <summary>REG.RU refused the address the call came from: it is not in the API settings of the account.</summary>
    AddressNotAllowed = 4,

    /// <summary>REG.RU could not be reached, or gave an answer the plugin cannot read.</summary>
    Unreachable = 5,

    /// <summary>REG.RU knows the account but does not let it use the API: it is blocked or its API access is off.</summary>
    AccountNotPermitted = 6,
}
