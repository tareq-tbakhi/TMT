namespace Medaigency.Identity.Application;

public sealed record MyProfileDto(string Subject, IReadOnlyCollection<string> Roles, Guid? OrganizationId, string? OrganizationName);
