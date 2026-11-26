namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Wire;

/// <summary>The parameters of <c>service/get_list</c>.</summary>
/// <param name="Servtype">The type of the services to list; <c>domain</c> lists the domains.</param>
internal sealed record RegRuListWire(string Servtype);
