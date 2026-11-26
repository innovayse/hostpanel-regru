namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Wire;

/// <summary>The parameters of <c>service/set_autorenew_flag</c>.</summary>
/// <param name="Dname">The domain name in its ASCII form.</param>
/// <param name="FlagValue">One to switch the automatic renewal on, zero to switch it off.</param>
internal sealed record RegRuFlagWire(string Dname, int FlagValue);
