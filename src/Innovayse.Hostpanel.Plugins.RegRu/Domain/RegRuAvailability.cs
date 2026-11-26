using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.RegRu.Domain;

/// <summary>What REG.RU says about one name it was asked to check.</summary>
/// <param name="State">The state of the name.</param>
/// <param name="Premium">
/// The price of a premium name that REG.RU states, or <see langword="null"/> for any other name and for a premium name
/// REG.RU states no price for.
/// </param>
public sealed record RegRuAvailability(RegRuAvailabilityState State, RegRuPremiumQuote? Premium = null);
