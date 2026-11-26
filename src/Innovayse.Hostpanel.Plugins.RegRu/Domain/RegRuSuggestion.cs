namespace Innovayse.Hostpanel.Plugins.RegRu.Domain;

/// <summary>A name REG.RU proposes and the zones it is free in.</summary>
/// <param name="Name">The proposed name without a zone.</param>
/// <param name="Zones">The zones the name is free in, without a leading dot.</param>
public sealed record RegRuSuggestion(string Name, IReadOnlyList<string> Zones);
