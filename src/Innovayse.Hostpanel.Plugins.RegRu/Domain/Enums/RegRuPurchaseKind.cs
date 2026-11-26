namespace Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;

/// <summary>What an order at REG.RU buys. The values start at 1 and 0 is not valid.</summary>
public enum RegRuPurchaseKind
{
    /// <summary>A new registration.</summary>
    Registration = 1,

    /// <summary>An incoming transfer.</summary>
    Transfer = 2,
}
