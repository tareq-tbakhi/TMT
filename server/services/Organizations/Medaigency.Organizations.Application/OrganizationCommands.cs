using Medaigency.Organizations.Domain;
using Medaigency.SharedKernel;

namespace Medaigency.Organizations.Application;

/// <summary>
/// The full stakeholder profile BZU records when it adds or edits an organisation (see <see cref="OrganizationProfile"/>).
/// On edit, Type and ParentId are ignored: they are fixed at registration. Permissions left out keep their current (or default) values.
/// </summary>
public sealed record RegisterOrganizationCommand(
    string Name,
    OrganizationType Type,
    Guid? ParentId,
    Capability[]? Capabilities,
    string[]? Coverage,
    string ContactName,
    string ContactPhone,
    string ContactEmail,
    string? RegistrationNumber,
    double? Latitude = null,
    double? Longitude = null,
    Offering[]? Offerings = null,
    string? BriefDescription = null,
    string? Description = null,
    string? NameAr = null,
    OperatingHours Hours = OperatingHours.OfficeHours,
    string? Activation = null,
    int? ResponseMinutes = null,
    string[]? Languages = null,
    Contact? AdminContact = null,
    Contact? EscalationContact = null,
    Site[]? Sites = null,
    FieldWork? FieldWork = null,
    OrganizationPermissions? Permissions = null,
    string? BriefDescriptionAr = null)
{
    internal OrganizationProfile ToProfile() => new(
        Name, Type, Capabilities ?? [], Coverage ?? [], ContactName, ContactPhone, ContactEmail, RegistrationNumber,
        this is { Latitude: { } latitude, Longitude: { } longitude } ? new GeoPoint(latitude, longitude) : null,
        Offerings, BriefDescription, Description, NameAr, Hours, Activation, ResponseMinutes, Languages,
        AdminContact, EscalationContact, Sites, FieldWork, BriefDescriptionAr);
}

/// <summary>Body of reject and suspend: the reason is stored with the decision.</summary>
public sealed record DecisionCommand(string Reason);

/// <summary>Write side of the stakeholder module: registration, profile edits and the approval lifecycle. <c>actor</c> is the caller's Keycloak subject.</summary>
public interface IOrganizationCommands
{
    Task<Result<OrganizationDto>> RegisterAsync(RegisterOrganizationCommand command, string actor, CancellationToken cancellationToken);

    Task<Result<OrganizationDto>> UpdateAsync(Guid id, RegisterOrganizationCommand command, string actor, CancellationToken cancellationToken);

    /// <summary>
    /// An organisation admin edits an organisation inside its own (its organisation or a unit below it), while the
    /// whole chain above is approved. Anything else reads as not found.
    /// </summary>
    Task<Result<OrganizationDto>> UpdateOwnAsync(Guid id, RegisterOrganizationCommand command, string actor, Guid actorOrganization, CancellationToken cancellationToken);

    Task<Result> ApproveChangeAsync(Guid id, string actor, CancellationToken cancellationToken);

    Task<Result> RejectChangeAsync(Guid id, DecisionCommand command, string actor, CancellationToken cancellationToken);

    Task<Result> ApproveAsync(Guid id, string actor, CancellationToken cancellationToken);

    Task<Result> RejectAsync(Guid id, DecisionCommand command, string actor, CancellationToken cancellationToken);

    Task<Result> SuspendAsync(Guid id, DecisionCommand command, string actor, CancellationToken cancellationToken);

    Task<Result> ReinstateAsync(Guid id, string actor, CancellationToken cancellationToken);
}

internal sealed class OrganizationCommands(
    IOrganizationRepository organizations, ILookupRepository lookups, IUnitOfWork unitOfWork, TimeProvider clock) : IOrganizationCommands
{
    public async Task<Result<OrganizationDto>> RegisterAsync(RegisterOrganizationCommand command, string actor, CancellationToken cancellationToken)
    {
        Organization? parent = null;
        if (command.ParentId is { } parentId && (parent = await organizations.GetForUpdateAsync(parentId, cancellationToken)) is null)
        {
            return Result<OrganizationDto>.Failure(Error.Validation("The parent organisation does not exist."));
        }

        var profile = command.ToProfile();
        if (await CheckLookupsAsync(profile, null, cancellationToken) is { } unknown)
        {
            return Result<OrganizationDto>.Failure(unknown);
        }

        var registered = Organization.Register(profile, parent, actor, clock.GetUtcNow(), command.Permissions);
        if (!registered.IsSuccess)
        {
            return Result<OrganizationDto>.Failure(registered.Error);
        }

        organizations.Add(registered.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result<OrganizationDto>.Success(registered.Value.ToDto());
    }

    public async Task<Result<OrganizationDto>> UpdateAsync(Guid id, RegisterOrganizationCommand command, string actor, CancellationToken cancellationToken)
    {
        if (await organizations.GetForUpdateAsync(id, cancellationToken) is not { } organization)
        {
            return Result<OrganizationDto>.Failure(Error.NotFound);
        }

        var profile = command.ToProfile();
        if (await CheckLookupsAsync(profile, organization, cancellationToken) is { } unknown)
        {
            return Result<OrganizationDto>.Failure(unknown);
        }

        var updated = organization.UpdateProfile(profile, command.Permissions, actor, clock.GetUtcNow());
        if (!updated.IsSuccess)
        {
            return Result<OrganizationDto>.Failure(updated.Error);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result<OrganizationDto>.Success(organization.ToDto());
    }

    public async Task<Result<OrganizationDto>> UpdateOwnAsync(
        Guid id, RegisterOrganizationCommand command, string actor, Guid actorOrganization, CancellationToken cancellationToken)
    {
        if (await organizations.GetForUpdateAsync(id, cancellationToken) is not { } organization
            || !await IsWithinApprovedAsync(organization, actorOrganization, cancellationToken))
        {
            return Result<OrganizationDto>.Failure(Error.NotFound);
        }

        var profile = command.ToProfile();
        if (await CheckLookupsAsync(profile, organization, cancellationToken) is { } unknown)
        {
            return Result<OrganizationDto>.Failure(unknown);
        }

        var updated = organization.UpdateOwnProfile(profile, actor, clock.GetUtcNow());
        if (!updated.IsSuccess)
        {
            return Result<OrganizationDto>.Failure(updated.Error);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result<OrganizationDto>.Success(organization.ToDto());
    }

    public Task<Result> ApproveChangeAsync(Guid id, string actor, CancellationToken cancellationToken) =>
        ChangeAsync(id, (organization, _, now) => organization.ApproveChange(actor, now), cancellationToken);

    public Task<Result> RejectChangeAsync(Guid id, DecisionCommand command, string actor, CancellationToken cancellationToken) =>
        ChangeAsync(id, (organization, _, now) => organization.RejectChange(command.Reason, actor, now), cancellationToken);

    /// <summary>True when <paramref name="root"/> is the organisation or above it, and every organisation up to the top is approved.</summary>
    private async Task<bool> IsWithinApprovedAsync(Organization organization, Guid root, CancellationToken cancellationToken)
    {
        var seen = false;
        Organization? current = organization;
        for (var depth = 0; current is not null && depth < 16; depth++)
        {
            if (current.Status != OrganizationStatus.Approved)
            {
                return false;
            }

            seen |= current.Id == root;
            if (current.ParentId is not { } parentId)
            {
                return seen;
            }

            current = await organizations.GetReadOnlyAsync(parentId, cancellationToken);
        }

        return false;
    }

    public Task<Result> ApproveAsync(Guid id, string actor, CancellationToken cancellationToken) =>
        ChangeAsync(id, (organization, parent, now) => organization.Approve(parent, actor, now), cancellationToken);

    public Task<Result> RejectAsync(Guid id, DecisionCommand command, string actor, CancellationToken cancellationToken) =>
        ChangeAsync(id, (organization, _, now) => organization.Reject(command.Reason, actor, now), cancellationToken);

    public Task<Result> SuspendAsync(Guid id, DecisionCommand command, string actor, CancellationToken cancellationToken) =>
        ChangeAsync(id, (organization, _, now) => organization.Suspend(command.Reason, actor, now), cancellationToken);

    public Task<Result> ReinstateAsync(Guid id, string actor, CancellationToken cancellationToken) =>
        ChangeAsync(id, (organization, parent, now) => organization.Reinstate(parent, actor, now), cancellationToken);

    /// <summary>
    /// Service kinds, units and team types must be active lookups. A code the organisation already uses stays valid after
    /// it is retired, so an edit elsewhere in the profile still saves.
    /// </summary>
    private async Task<Error?> CheckLookupsAsync(OrganizationProfile profile, Organization? existing, CancellationToken cancellationToken)
    {
        var offerings = (profile.Offerings ?? []).Where(o => o is not null).ToList();
        var teamTypes = profile.FieldWork is { InField: true, TeamTypes: { } types } ? types : [];
        if (teamTypes.Count == 0 && offerings.All(o => o.Kind is null && o.Unit is null))
        {
            return null;
        }

        var active = await lookups.ListAsync(includeInactive: false, cancellationToken);
        bool Known(LookupKind kind, string code, Capability? category = null) =>
            active.Any(l => l.Kind == kind && l.Code == code && (kind != LookupKind.ServiceKind || l.Category == category));

        // Messages never repeat the submitted code: it is unchecked input.
        if (offerings.Any(o => o.Kind is { } kind && !Known(LookupKind.ServiceKind, kind, o.Capability)
                && existing?.Offerings.Any(e => e.Capability == o.Capability && e.Kind == kind) != true))
        {
            return Error.Validation("A service has a kind that is not an active kind of its capability.");
        }

        if (offerings.Any(o => o.Unit is { } unit && !Known(LookupKind.CapacityUnit, unit) && existing?.Offerings.Any(e => e.Unit == unit) != true))
        {
            return Error.Validation("A service has a unit that is not an active capacity unit.");
        }

        return teamTypes.Any(t => !Known(LookupKind.TeamType, t) && existing?.FieldTeamTypes.Contains(t) != true)
            ? Error.Validation("A field team type is not an active team type.")
            : null;
    }

    private async Task<Result> ChangeAsync(Guid id, Func<Organization, Organization?, DateTimeOffset, Result> change, CancellationToken cancellationToken)
    {
        if (await organizations.GetForUpdateAsync(id, cancellationToken) is not { } organization)
        {
            return Result.Failure(Error.NotFound);
        }

        var parent = organization.ParentId is { } parentId ? await organizations.GetReadOnlyAsync(parentId, cancellationToken) : null;
        var result = change(organization, parent, clock.GetUtcNow());
        if (result.IsSuccess)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return result;
    }
}
