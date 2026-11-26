namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Wire;

/// <summary>The parameters of <c>zone/update_records</c>.</summary>
/// <param name="Domains">The domain whose zone is changed.</param>
/// <param name="ActionList">The steps, run in order; the first that fails stops the rest.</param>
internal sealed record RegRuZoneUpdateWire(
    IReadOnlyList<RegRuDomainRefWire> Domains,
    IReadOnlyList<RegRuZoneActionWire> ActionList);
