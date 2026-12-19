namespace Medaigency.Organizations.Domain;

/// <summary>
/// What BZU records when it adds a stakeholder: identity, how it works, its services and where it gives them, field work
/// and contacts. The focal point (ContactName/Phone/Email) is the 24/7 operational contact the EOC calls.
/// </summary>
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
    IReadOnlyCollection<Offering>? Offerings = null,
    string? BriefDescription = null,
    string? Description = null,
    string? NameAr = null,
    OperatingHours Hours = OperatingHours.OfficeHours,
    string? Activation = null,
    int? ResponseMinutes = null,
    IReadOnlyCollection<string>? Languages = null,
    Contact? AdminContact = null,
    Contact? EscalationContact = null,
    IReadOnlyCollection<Site>? Sites = null,
    FieldWork? FieldWork = null,
    string? BriefDescriptionAr = null);
