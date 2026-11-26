namespace Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;

/// <summary>What REG.RU says about a name it was asked to check. The values start at 1 and 0 is not valid.</summary>
public enum RegRuAvailabilityState
{
    /// <summary>The name can be registered at the standard price of its zone.</summary>
    Available = 1,

    /// <summary>The name is already registered.</summary>
    Registered = 2,

    /// <summary>REG.RU does not accept the name, or does not sell its zone.</summary>
    InvalidName = 3,

    /// <summary>The name can be registered, but at a premium price.</summary>
    Premium = 4,

    /// <summary>The name cannot be registered for a reason REG.RU gives that none of the other values names.</summary>
    Unavailable = 5,

    /// <summary>The name is reserved or on a stop list of the registry, so it is not offered for registration.</summary>
    Reserved = 6,

    /// <summary>REG.RU does not sell the zone of the name.</summary>
    TldNotSupported = 7,
}
