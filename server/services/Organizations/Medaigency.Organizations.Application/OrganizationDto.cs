using Medaigency.Organizations.Domain;

namespace Medaigency.Organizations.Application;

public sealed record OrganizationDto(
    Guid Id,
    string Name,
    OrganizationType Type,
    Guid? ParentId,
    OrganizationStatus Status,
    IReadOnlyList<Capability> Capabilities,
    IReadOnlyList<string> Coverage,
    string ContactName,
    string ContactPhone,
    string ContactEmail,
    string? RegistrationNumber,
    double? Latitude,
    double? Longitude,
    IReadOnlyList<Offering> Offerings,
    DateTimeOffset RegisteredAt,
    DateTimeOffset? DecidedAt,
    string? StatusReason,
    string? NameAr,
    string BriefDescription,
    string? Description,
    OperatingHours Hours,
    string? Activation,
    int? ResponseMinutes,
    IReadOnlyList<string> Languages,
    Contact? AdminContact,
    Contact? EscalationContact,
    IReadOnlyList<Site> Sites,
    FieldWork FieldWork,
    OrganizationPermissions Permissions,
    DateTimeOffset? ChangedAt);

internal static class OrganizationMapping
{
    public static OrganizationDto ToDto(this Organization o) => new(
        o.Id, o.Name, o.Type, o.ParentId, o.Status, o.Capabilities, o.Coverage, o.ContactName, o.ContactPhone, o.ContactEmail,
        o.RegistrationNumber, o.Latitude, o.Longitude, o.Offerings, o.RegisteredAt, o.DecidedAt, o.StatusReason,
        o.NameAr, o.BriefDescription, o.Description, o.Hours, o.Activation, o.ResponseMinutes, o.Languages,
        o.AdminContact, o.EscalationContact, o.Sites,
        new FieldWork(o.WorksInField, o.FieldTeamTypes, o.FieldStaff, o.MobileUnits),
        new OrganizationPermissions(o.PermittedModules, o.PermittedRegions, o.Sensitivity, o.MaxUsers, o.PartnerAccountDays),
        o.ChangedAt);
}
