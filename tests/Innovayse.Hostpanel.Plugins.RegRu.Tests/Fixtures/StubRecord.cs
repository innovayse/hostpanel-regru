namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Fixtures;

/// <summary>One record of the zone the stand-in REG.RU hosts for a domain.</summary>
/// <param name="Type">The record type as REG.RU spells it.</param>
/// <param name="Host">The host name relative to the zone.</param>
/// <param name="Value">The content of the record.</param>
/// <param name="Priority">The priority of an MX or SRV record, or <see langword="null"/>.</param>
public sealed record StubRecord(string Type, string Host, string Value, int? Priority);
