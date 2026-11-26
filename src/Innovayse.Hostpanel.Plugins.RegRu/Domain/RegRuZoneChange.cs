namespace Innovayse.Hostpanel.Plugins.RegRu.Domain;

/// <summary>
/// One step of a change of the zone: a record added or removed. REG.RU runs the steps of one request in order and stops
/// at the first that fails.
/// </summary>
/// <param name="Remove"><see langword="true"/> to remove the record, <see langword="false"/> to add it.</param>
/// <param name="Record">The record.</param>
public sealed record RegRuZoneChange(bool Remove, RegRuZoneRecord Record);
