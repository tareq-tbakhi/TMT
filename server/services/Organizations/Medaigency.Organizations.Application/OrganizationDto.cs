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
    string? StatusReason);

internal static class OrganizationMapping
{
    public static OrganizationDto ToDto(this Organization organization) => new(
        organization.Id,
        organization.Name,
        organization.Type,
        organization.ParentId,
        organization.Status,
        organization.Capabilities,
        organization.Coverage,
        organization.ContactName,
        organization.ContactPhone,
        organization.ContactEmail,
        organization.RegistrationNumber,
        organization.Latitude,
        organization.Longitude,
        organization.Offerings,
        organization.RegisteredAt,
        organization.DecidedAt,
        organization.StatusReason);
}
