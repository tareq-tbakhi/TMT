namespace Medaigency.Organizations.Domain;

/// <summary>What a registrant enters for a new organisation, including the focal point and vetting data the EOC Supervisor checks.</summary>
public sealed record OrganizationProfile(
    string Name,
    OrganizationType Type,
    IReadOnlyCollection<Capability> Capabilities,
    IReadOnlyCollection<string> Coverage,
    string ContactName,
    string ContactPhone,
    string ContactEmail,
    string? RegistrationNumber,
    GeoPoint? Location = null,
    IReadOnlyCollection<Offering>? Offerings = null);
