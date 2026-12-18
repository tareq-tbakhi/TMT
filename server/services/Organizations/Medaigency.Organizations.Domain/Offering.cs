namespace Medaigency.Organizations.Domain;

/// <summary>
/// One service an organisation offers within a capability, such as "ICU beds" (kind icu-beds) with a capacity of 12 beds.
/// Kind and Unit are lookup codes.
/// </summary>
public sealed record Offering(Capability Capability, string Description, int? Capacity, string? Kind = null, string? Unit = null);
