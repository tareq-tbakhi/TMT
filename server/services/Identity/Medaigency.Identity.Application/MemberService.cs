using System.Security.Cryptography;
using Medaigency.Identity.Domain;
using Medaigency.SharedKernel;

namespace Medaigency.Identity.Application;

public sealed record AddMemberCommand(
    Guid OrganizationId, string Email, string FirstName, string LastName, string Role,
    Guid? TeamId = null, IReadOnlyCollection<string>? Skills = null, string? Phone = null, DateOnly? AccessUntil = null)
{
    public MemberDetails Details => new(Role, TeamId, Skills, Phone, AccessUntil);
}

public sealed record UpdateMemberCommand(string Role, Guid? TeamId, IReadOnlyCollection<string>? Skills, string? Phone, DateOnly? AccessUntil)
{
    public MemberDetails Details => new(Role, TeamId, Skills, Phone, AccessUntil);
}

public sealed record MemberDto(
    Guid Id, Guid OrganizationId, string Email, string FirstName, string LastName, string Role, bool IsDisabled, DateTimeOffset CreatedAt,
    Guid? TeamId, IReadOnlyList<string> Skills, string? Phone, DateOnly? AccessUntil);

/// <summary>The member and the one-time password to hand over. The password is never stored or logged.</summary>
public sealed record AddedMemberDto(MemberDto Member, string TemporaryPassword);

/// <summary>A new one-time password after a reset; shown once, like the first one.</summary>
public sealed record SignInResetDto(string TemporaryPassword);

/// <summary>
/// The users of an organisation (FR-ADMIN-10): add, change role and field details, disable, and reset a lost sign-in.
/// <see cref="OrganizationAccess"/> decides which organisations the caller reaches.
/// </summary>
public interface IMemberService
{
    Task<Result<IReadOnlyList<MemberDto>>> ListAsync(Guid organizationId, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<string>>> AssignableRolesAsync(Guid organizationId, CancellationToken cancellationToken);

    Task<Result<AddedMemberDto>> AddAsync(AddMemberCommand command, CancellationToken cancellationToken);

    Task<Result<MemberDto>> UpdateAsync(Guid memberId, UpdateMemberCommand command, CancellationToken cancellationToken);

    Task<Result> SetDisabledAsync(Guid memberId, bool disabled, CancellationToken cancellationToken);

    Task<Result<SignInResetDto>> ResetSignInAsync(Guid memberId, CancellationToken cancellationToken);
}

internal sealed class MemberService(
    OrganizationAccess access,
    IUserProfileRepository members,
    IFieldTeamRepository teams,
    IOrganizationDirectory organizations,
    IIdentityProvider identityProvider,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : IMemberService
{
    private const string PasswordAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";

    public async Task<Result<IReadOnlyList<MemberDto>>> ListAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        var organization = await access.AuthorizeAsync(organizationId, manage: false, cancellationToken);
        return organization.IsSuccess
            ? Result<IReadOnlyList<MemberDto>>.Success([.. (await members.ListByOrganizationAsync(organizationId, cancellationToken)).Select(ToDto)])
            : Result<IReadOnlyList<MemberDto>>.Failure(organization.Error);
    }

    public async Task<Result<IReadOnlyList<string>>> AssignableRolesAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        var organization = await access.AuthorizeAsync(organizationId, manage: true, cancellationToken);
        return organization.IsSuccess
            ? Result<IReadOnlyList<string>>.Success(organization.Value.IsApproved ? Roles(organization.Value) : [])
            : Result<IReadOnlyList<string>>.Failure(organization.Error);
    }

    public async Task<Result<AddedMemberDto>> AddAsync(AddMemberCommand command, CancellationToken cancellationToken)
    {
        var valid = UserProfile.Validate(command.Email, command.FirstName, command.LastName);
        if (valid.IsSuccess)
        {
            valid = UserProfile.ValidateDetails(command.Details, clock.GetUtcNow());
        }

        if (!valid.IsSuccess)
        {
            return Result<AddedMemberDto>.Failure(valid.Error);
        }

        var organization = await access.AuthorizeAsync(command.OrganizationId, manage: true, cancellationToken);
        if (!organization.IsSuccess)
        {
            return Result<AddedMemberDto>.Failure(organization.Error);
        }

        var checkedDetails = await CheckAsync(organization.Value, command.Details, null, cancellationToken);
        if (checkedDetails is not null)
        {
            return Result<AddedMemberDto>.Failure(checkedDetails);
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

        var password = NewPassword();
        var account = await identityProvider.CreateAccountAsync(
            new NewAccount(email, command.FirstName.Trim(), command.LastName.Trim(), command.Role, password, command.OrganizationId), cancellationToken);
        if (!account.IsSuccess)
        {
            return Result<AddedMemberDto>.Failure(account.Error);
        }

        var member = UserProfile.Create(account.Value, command.OrganizationId, email, command.FirstName, command.LastName, command.Details, access.Subject, clock.GetUtcNow());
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

    public async Task<Result<MemberDto>> UpdateAsync(Guid memberId, UpdateMemberCommand command, CancellationToken cancellationToken)
    {
        var (member, organization) = await ReachAsync(memberId, cancellationToken);
        if (!organization.IsSuccess)
        {
            return Result<MemberDto>.Failure(organization.Error);
        }

        var checkedDetails = await CheckAsync(organization.Value, command.Details, member, cancellationToken);
        if (checkedDetails is not null)
        {
            return Result<MemberDto>.Failure(checkedDetails);
        }

        var oldRole = member!.Role;
        var updated = member.UpdateDetails(command.Details, access.Subject, clock.GetUtcNow());
        if (!updated.IsSuccess)
        {
            return Result<MemberDto>.Failure(updated.Error);
        }

        if (oldRole != member.Role)
        {
            // Keycloak first: if it fails, nothing is saved and the member keeps the old role everywhere.
            await identityProvider.ChangeRoleAsync(member.Subject, oldRole, member.Role, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result<MemberDto>.Success(ToDto(member));
    }

    public async Task<Result> SetDisabledAsync(Guid memberId, bool disabled, CancellationToken cancellationToken)
    {
        var (member, organization) = await ReachAsync(memberId, cancellationToken);
        if (!organization.IsSuccess)
        {
            return Result.Failure(organization.Error);
        }

        var changed = member!.SetDisabled(disabled, access.Subject, clock.GetUtcNow());
        if (!changed.IsSuccess)
        {
            return changed;
        }

        await identityProvider.SetEnabledAsync(member.Subject, !disabled, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<Result<SignInResetDto>> ResetSignInAsync(Guid memberId, CancellationToken cancellationToken)
    {
        var (member, organization) = await ReachAsync(memberId, cancellationToken);
        if (!organization.IsSuccess)
        {
            return Result<SignInResetDto>.Failure(organization.Error);
        }

        var recorded = member!.RecordSignInReset(access.Subject, clock.GetUtcNow());
        if (!recorded.IsSuccess)
        {
            return Result<SignInResetDto>.Failure(recorded.Error);
        }

        var password = NewPassword();
        await identityProvider.ResetSignInAsync(member.Subject, password, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result<SignInResetDto>.Success(new SignInResetDto(password));
    }

    /// <summary>The member, if the caller may change them: their organisation is within reach and their role is one the caller could give.</summary>
    private async Task<(UserProfile? Member, Result<OrganizationInfo> Organization)> ReachAsync(Guid memberId, CancellationToken cancellationToken)
    {
        if (await members.GetForUpdateAsync(memberId, cancellationToken) is not { } member)
        {
            return (null, Result<OrganizationInfo>.Failure(Error.NotFound));
        }

        var organization = await access.AuthorizeAsync(member.OrganizationId, manage: true, cancellationToken);
        if (organization.IsSuccess && !access.MayChange(organization.Value, member.Role))
        {
            return (member, Result<OrganizationInfo>.Failure(Error.Conflict("Only the system admin can change this account.")));
        }

        return (member, organization);
    }

    /// <summary>
    /// Role from the organisation's template; team of the same organisation; skills from the active Skill lookups,
    /// except ones the member already holds. Null when everything fits. Messages never repeat submitted codes.
    /// </summary>
    private async Task<Error?> CheckAsync(OrganizationInfo organization, MemberDetails details, UserProfile? existing, CancellationToken cancellationToken)
    {
        if (!organization.IsApproved)
        {
            return Error.Conflict("Users can be added or changed only in an approved organisation.");
        }

        if (details.Role != existing?.Role && !Roles(organization).Contains(details.Role))
        {
            return Error.Validation("This role cannot be given in this organisation.");
        }

        if (details.TeamId is { } teamId && teamId != existing?.TeamId
            && (await teams.GetForUpdateAsync(teamId, cancellationToken))?.OrganizationId != organization.Id)
        {
            return Error.Validation("The team must belong to the same organisation.");
        }

        var added = (details.Skills ?? []).Except(existing?.Skills ?? []).ToList();
        if (added.Count == 0)
        {
            return null;
        }

        var active = await organizations.ActiveLookupCodesAsync("Skill", cancellationToken);
        return active is null ? Error.Conflict("The list of skills cannot be checked right now; try again.")
            : added.Any(skill => !active.Contains(skill)) ? Error.Validation("A skill is not an active skill.")
            : null;
    }

    private IReadOnlyList<string> Roles(OrganizationInfo organization) =>
        RoleTemplates.Assignable(organization.Type, organization.Capabilities, access.IsPlatformAdmin);

    private static string NewPassword() => RandomNumberGenerator.GetString(PasswordAlphabet, 16);

    internal static MemberDto ToDto(UserProfile member) =>
        new(member.Id, member.OrganizationId, member.Email, member.FirstName, member.LastName, member.Role, member.IsDisabled, member.CreatedAt,
            member.TeamId, member.Skills, member.Phone, member.AccessUntil);
}
