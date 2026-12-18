namespace Medaigency.Organizations.Domain;

/// <summary>What an organisation offers for one of its capabilities, such as "ICU beds" with a capacity of 12.</summary>
public sealed record Offering(Capability Capability, string Description, int? Capacity);
