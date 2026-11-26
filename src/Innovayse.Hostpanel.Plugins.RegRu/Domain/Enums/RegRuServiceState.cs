namespace Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;

/// <summary>
/// The state of a service of the account, as the letter of <c>service/get_info</c> and <c>service/get_list</c> says it.
/// The values start at 1 and 0 is not valid.
/// </summary>
public enum RegRuServiceState
{
    /// <summary>State <c>N</c>: the order exists but the domain is not registered or transferred yet.</summary>
    Inactive = 1,

    /// <summary>State <c>A</c>: the service is live.</summary>
    Active = 2,

    /// <summary>State <c>S</c>: the service is suspended, a domain is held but taken off delegation.</summary>
    Suspended = 3,

    /// <summary>State <c>D</c>: the service was deleted, so the account no longer holds the domain.</summary>
    Deleted = 4,

    /// <summary>State <c>O</c>: the domain was transferred to another registrar, so the account no longer holds it.</summary>
    Transferred = 5,

    /// <summary>A letter the plugin does not know.</summary>
    Unknown = 6,
}
