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
    string? BriefDescriptionAr,
    string? Description,
    OperatingHours Hours,
    string? Activation,
    int? ResponseMinutes,
    IReadOnlyList<string> Languages,
    Contact? AdminContact,
    Contact? EscalationContact,
    IReadOnlyList<Site> Sites,
    FieldWork FieldWork,
    OrganizationPermissions? Permissions,
    DateTimeOffset? ChangedAt,
    ProfileChange? PendingChange,
    string? ChangeRejectionReason);

/// <summary>What everyone signed in sees in lists: enough for the map, the tree and pickers. The full profile is read by id.</summary>
public sealed record OrganizationSummaryDto(
    Guid Id,
    string Name,
    string? NameAr,
    OrganizationType Type,
    Guid? ParentId,
    OrganizationStatus Status,
    string BriefDescription,
    string? BriefDescriptionAr,
    IReadOnlyList<Capability> Capabilities,
    IReadOnlyList<string> Coverage,
    double? Latitude,
    double? Longitude,
    IReadOnlyList<Offering> Offerings,
    string ContactName,
    string ContactPhone,
    string ContactEmail,
    bool HasPendingChange);

public static class OrganizationViews
{
    /// <summary>The profile without what only the platform and the organisation itself may see: extra contacts, vetting data, permissions and requests.</summary>
    public static OrganizationDto Public(this OrganizationDto dto) => dto with
    {
        AdminContact = null,
        EscalationContact = null,
        RegistrationNumber = null,
        StatusReason = null,
        Permissions = null,
        PendingChange = null,
        ChangeRejectionReason = null,
    };
}

internal static class OrganizationMapping
{

    public static OrganizationDto ToDto(this Organization o) => new(
        o.Id, o.Name, o.Type, o.ParentId, o.Status, o.Capabilities, o.Coverage, o.ContactName, o.ContactPhone, o.ContactEmail,
        o.RegistrationNumber, o.Latitude, o.Longitude, o.Offerings, o.RegisteredAt, o.DecidedAt, o.StatusReason,
        o.NameAr, o.BriefDescription, o.BriefDescriptionAr, o.Description, o.Hours, o.Activation, o.ResponseMinutes, o.Languages,
        o.AdminContact, o.EscalationContact, o.Sites,
        new FieldWork(o.WorksInField, o.FieldTeamTypes, o.FieldStaff, o.MobileUnits),
        o.CurrentPermissions(),
        o.ChangedAt, o.PendingChange, o.ChangeRejectionReason);
}
