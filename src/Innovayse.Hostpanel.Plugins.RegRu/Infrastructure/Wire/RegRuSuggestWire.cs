namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Wire;

/// <summary>The parameters of <c>domain/get_suggest</c>.</summary>
/// <param name="Word">The search term.</param>
/// <param name="Tlds">The zones to suggest, or <see langword="null"/> for the choice of REG.RU.</param>
internal sealed record RegRuSuggestWire(string Word, IReadOnlyList<string>? Tlds);
