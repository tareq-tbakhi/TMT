using System.Security.Cryptography;
using Medaigency.Identity.Domain;
using Medaigency.SharedKernel;

namespace Medaigency.Identity.Application;

public sealed record AddMemberCommand(Guid OrganizationId, string Email, string FirstName, string LastName, string Role);

public sealed record MemberDto(Guid Id, Guid OrganizationId, string Email, string FirstName, string LastName, string Role, bool IsDisabled, DateTimeOffset CreatedAt);

/// <summary>The new member and the one-time password to hand over. The password is never stored or logged.</summary>
public sealed record AddedMemberDto(MemberDto Member, string TemporaryPassword);

/// <summary>
/// The users of an organisation (FR-ADMIN-10). The system admin manages every organisation; an organisation admin only
/// their own organisation and the units below it; the EOC supervisor may look. Anything else reads as not found.
/// </summary>
public interface IMemberService
{
    Task<Result<IReadOnlyList<MemberDto>>> ListAsync(Guid organizationId, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<string>>> AssignableRolesAsync(Guid organizationId, CancellationToken cancellationToken);

    Task<Result<AddedMemberDto>> AddAsync(AddMemberCommand command, CancellationToken cancellationToken);

    Task<Result> SetDisabledAsync(Guid memberId, bool disabled, CancellationToken cancellationToken);
}

internal sealed class MemberService(
    ICurrentUser user,
    IUserProfileRepository members,
    IOrganizationDirectory organizations,
    IIdentityProvider identityProvider,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : IMemberService
{
    private const string PasswordAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";

    private bool IsPlatformAdmin => user.Roles.Contains(PlatformRoles.SystemAdmin);

    public async Task<Result<IReadOnlyList<MemberDto>>> ListAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        var organization = await AuthorizeAsync(organizationId, manage: false, cancellationToken);
        return organization.IsSuccess
            ? Result<IReadOnlyList<MemberDto>>.Success([.. (await members.ListByOrganizationAsync(organizationId, cancellationToken)).Select(ToDto)])
            : Result<IReadOnlyList<MemberDto>>.Failure(organization.Error);
    }

    public async Task<Result<IReadOnlyList<string>>> AssignableRolesAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        var organization = await AuthorizeAsync(organizationId, manage: true, cancellationToken);
        return organization.IsSuccess
            ? Result<IReadOnlyList<string>>.Success(organization.Value.IsApproved ? RoleTemplates.Assignable(organization.Value.Type, organization.Value.Capabilities, IsPlatformAdmin) : [])
            : Result<IReadOnlyList<string>>.Failure(organization.Error);
    }

    public async Task<Result<AddedMemberDto>> AddAsync(AddMemberCommand command, CancellationToken cancellationToken)
    {
        var valid = UserProfile.Validate(command.Email, command.FirstName, command.LastName);
        if (!valid.IsSuccess)
        {
            return Result<AddedMemberDto>.Failure(valid.Error);
        }

        var organization = await AuthorizeAsync(command.OrganizationId, manage: true, cancellationToken);
        if (!organization.IsSuccess)
        {
            return Result<AddedMemberDto>.Failure(organization.Error);
        }

        if (!organization.Value.IsApproved)
        {
            return Result<AddedMemberDto>.Failure(Error.Conflict("Users can be added only to an approved organisation."));
        }

        if (!RoleTemplates.Assignable(organization.Value.Type, organization.Value.Capabilities, IsPlatformAdmin).Contains(command.Role))
        {
            return Result<AddedMemberDto>.Failure(Error.Validation("This role cannot be given in this organisation."));
        }

        if (await members.CountByOrganizationAsync(command.OrganizationId, cancellationToken) >= organization.Value.MaxUsers)
        {
            return Result<AddedMemberDto>.Failure(Error.Conflict($"This organisation may have {organization.Value.MaxUsers} users; ask BZU to raise the limit."));
        }

        var email = command.Email.Trim().ToLowerInvariant();
        if (await members.EmailExistsAsync(email, cancellationToken))
        {
            return Result<AddedMemberDto>.Failure(Error.Conflict("A user with this email already exists."));
        }

        var password = RandomNumberGenerator.GetString(PasswordAlphabet, 16);
        var account = await identityProvider.CreateAccountAsync(
            new NewAccount(email, command.FirstName.Trim(), command.LastName.Trim(), command.Role, password), cancellationToken);
        if (!account.IsSuccess)
        {
            return Result<AddedMemberDto>.Failure(account.Error);
        }

        var member = UserProfile.Create(account.Value, command.OrganizationId, email, command.FirstName, command.LastName, command.Role, user.Subject, clock.GetUtcNow());
        members.Add(member);
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (Exception saveError)
        {
            // No account without a membership: an orphan could sign in with no organisation behind it.
            try
            {
                await identityProvider.DeleteAccountAsync(account.Value, CancellationToken.None);
            }
            catch (Exception deleteError)
            {
                throw new AggregateException("The membership was not saved and its Keycloak account could not be removed.", saveError, deleteError);
            }

            throw;
        }

        return Result<AddedMemberDto>.Success(new AddedMemberDto(ToDto(member), password));
    }

    public async Task<Result> SetDisabledAsync(Guid memberId, bool disabled, CancellationToken cancellationToken)
    {
        if (await members.GetForUpdateAsync(memberId, cancellationToken) is not { } member)
        {
            return Result.Failure(Error.NotFound);
        }

        var organization = await AuthorizeAsync(member.OrganizationId, manage: true, cancellationToken);
        if (!organization.IsSuccess)
        {
            return Result.Failure(organization.Error);
        }

        if (!IsPlatformAdmin && !RoleTemplates.Assignable(organization.Value.Type, organization.Value.Capabilities, byPlatformAdmin: false).Contains(member.Role))
        {
            // Deny by default: an organisation admin changes only the staff roles they could give, never another admin or a platform user.
            return Result.Failure(Error.Conflict("Only the system admin can disable or enable this account."));
        }

        var changed = member.SetDisabled(disabled, user.Subject, clock.GetUtcNow());
        if (!changed.IsSuccess)
        {
            return changed;
        }

        await identityProvider.SetEnabledAsync(member.Subject, !disabled, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    /// <summary>Organisations outside the caller's reach read as not found, so their existence is not revealed.</summary>
    private async Task<Result<OrganizationInfo>> AuthorizeAsync(Guid organizationId, bool manage, CancellationToken cancellationToken)
    {
        if (await organizations.GetAsync(organizationId, cancellationToken) is not { } organization)
        {
            return Result<OrganizationInfo>.Failure(Error.NotFound);
        }

        if (IsPlatformAdmin || (!manage && user.Roles.Contains(PlatformRoles.EocSupervisor)))
        {
            return Result<OrganizationInfo>.Success(organization);
        }

        // An organisation admin acts only inside their own approved organisation and the units below it.
        return user.Roles.Contains(RoleTemplates.OrgAdmin)
            && organization.IsApproved
            && await members.GetBySubjectAsync(user.Subject, cancellationToken) is { IsDisabled: false, Role: RoleTemplates.OrgAdmin } me
            && organization.IsWithin(me.OrganizationId)
                ? Result<OrganizationInfo>.Success(organization)
                : Result<OrganizationInfo>.Failure(Error.NotFound);
    }

    private static MemberDto ToDto(UserProfile member) =>
        new(member.Id, member.OrganizationId, member.Email, member.FirstName, member.LastName, member.Role, member.IsDisabled, member.CreatedAt);
}
