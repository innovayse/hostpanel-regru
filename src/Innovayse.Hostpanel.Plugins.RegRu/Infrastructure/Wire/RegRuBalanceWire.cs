namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Wire;

/// <summary>The parameters of <c>user/get_balance</c>.</summary>
/// <param name="Currency">The currency of the amount.</param>
internal sealed record RegRuBalanceWire(string Currency);
