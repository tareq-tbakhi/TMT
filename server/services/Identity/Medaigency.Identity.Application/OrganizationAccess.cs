using Medaigency.Identity.Domain;
using Medaigency.SharedKernel;

namespace Medaigency.Identity.Application;

/// <summary>
/// Who may see and manage an organisation's users and teams: the system admin every organisation; an organisation admin
/// their own approved organisation and the units below it; the EOC supervisor may look. Anything else reads as not found,
/// so an organisation's existence is not revealed.
/// </summary>
internal sealed class OrganizationAccess(ICurrentUser user, IUserProfileRepository members, IOrganizationDirectory organizations)
{
    public bool IsPlatformAdmin => user.Roles.Contains(PlatformRoles.SystemAdmin);

    public string Subject => user.Subject;

    public async Task<Result<OrganizationInfo>> AuthorizeAsync(Guid organizationId, bool manage, CancellationToken cancellationToken)
    {
        if (await organizations.GetAsync(organizationId, cancellationToken) is not { } organization)
        {
            return Result<OrganizationInfo>.Failure(Error.NotFound);
        }

        if (IsPlatformAdmin || (!manage && user.Roles.Contains(PlatformRoles.EocSupervisor)))
        {
            return Result<OrganizationInfo>.Success(organization);
        }

        return user.Roles.Contains(RoleTemplates.OrgAdmin)
            && organization.IsApproved
            && await members.GetBySubjectAsync(user.Subject, cancellationToken) is { IsDisabled: false, Role: RoleTemplates.OrgAdmin } me
            && organization.IsWithin(me.OrganizationId)
                ? Result<OrganizationInfo>.Success(organization)
                : Result<OrganizationInfo>.Failure(Error.NotFound);
    }

    /// <summary>
    /// Deny by default: an organisation admin changes only accounts whose role they could give themselves, never another
    /// admin or a platform user.
    /// </summary>
    public bool MayChange(OrganizationInfo organization, string role) =>
        IsPlatformAdmin || RoleTemplates.Assignable(organization.Type, organization.Capabilities, byPlatformAdmin: false).Contains(role);
}
