namespace Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Wire;

/// <summary>The parameters of <c>domain/set_new_authinfo</c>, which replaces the authorization code of a transfer.</summary>
/// <param name="Dname">The domain name in its ASCII form.</param>
/// <param name="Authinfo">The new authorization code; a secret, so it is never logged.</param>
internal sealed record RegRuAuthCodeWire(string Dname, string Authinfo);
