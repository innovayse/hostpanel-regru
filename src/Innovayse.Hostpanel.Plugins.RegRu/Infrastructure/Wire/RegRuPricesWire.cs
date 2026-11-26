namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Wire;

/// <summary>The parameters of <c>domain/get_prices</c>.</summary>
/// <param name="ShowRenewData">One to include the renewal prices.</param>
/// <param name="Currency">The currency of the prices.</param>
internal sealed record RegRuPricesWire(int ShowRenewData, string Currency);
