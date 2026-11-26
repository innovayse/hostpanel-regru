namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Wire;

/// <summary>
/// The parameters of <c>service/renew</c>. It names no way to pay, so REG.RU charges the prepaid balance and never opens
/// a bill for later.
/// </summary>
/// <param name="Domains">The domain to renew.</param>
/// <param name="Period">The term in years.</param>
internal sealed record RegRuRenewWire(IReadOnlyList<RegRuDomainRefWire> Domains, int Period);
