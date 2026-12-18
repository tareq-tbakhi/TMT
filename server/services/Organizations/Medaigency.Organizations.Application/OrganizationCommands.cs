using Medaigency.Organizations.Domain;
using Medaigency.SharedKernel;

namespace Medaigency.Organizations.Application;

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
    Offering[]? Offerings = null);

/// <summary>Body of reject and suspend: the reason is stored with the decision.</summary>
public sealed record DecisionCommand(string Reason);

/// <summary>Write side of the stakeholder module: registration and the approval lifecycle. <c>actor</c> is the caller's Keycloak subject.</summary>
public interface IOrganizationCommands
{
    Task<Result<OrganizationDto>> RegisterAsync(RegisterOrganizationCommand command, string actor, CancellationToken cancellationToken);

    Task<Result> ApproveAsync(Guid id, string actor, CancellationToken cancellationToken);

    Task<Result> RejectAsync(Guid id, DecisionCommand command, string actor, CancellationToken cancellationToken);

    Task<Result> SuspendAsync(Guid id, DecisionCommand command, string actor, CancellationToken cancellationToken);

    Task<Result> ReinstateAsync(Guid id, string actor, CancellationToken cancellationToken);
}

internal sealed class OrganizationCommands(IOrganizationRepository organizations, IUnitOfWork unitOfWork, TimeProvider clock) : IOrganizationCommands
{
    public async Task<Result<OrganizationDto>> RegisterAsync(RegisterOrganizationCommand command, string actor, CancellationToken cancellationToken)
    {
        Organization? parent = null;
        if (command.ParentId is { } parentId && (parent = await organizations.GetForUpdateAsync(parentId, cancellationToken)) is null)
        {
            return Result<OrganizationDto>.Failure(Error.Validation("The parent organisation does not exist."));
        }

        var profile = new OrganizationProfile(
            command.Name, command.Type, command.Capabilities ?? [], command.Coverage ?? [],
            command.ContactName, command.ContactPhone, command.ContactEmail, command.RegistrationNumber,
            command is { Latitude: { } latitude, Longitude: { } longitude } ? new GeoPoint(latitude, longitude) : null,
            command.Offerings);
        var registered = Organization.Register(profile, parent, actor, clock.GetUtcNow());
        if (!registered.IsSuccess)
        {
            return Result<OrganizationDto>.Failure(registered.Error);
        }

        organizations.Add(registered.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result<OrganizationDto>.Success(registered.Value.ToDto());
    }

    public Task<Result> ApproveAsync(Guid id, string actor, CancellationToken cancellationToken) =>
        ChangeAsync(id, (organization, parent, now) => organization.Approve(parent, actor, now), cancellationToken);

    public Task<Result> RejectAsync(Guid id, DecisionCommand command, string actor, CancellationToken cancellationToken) =>
        ChangeAsync(id, (organization, _, now) => organization.Reject(command.Reason, actor, now), cancellationToken);

    public Task<Result> SuspendAsync(Guid id, DecisionCommand command, string actor, CancellationToken cancellationToken) =>
        ChangeAsync(id, (organization, _, now) => organization.Suspend(command.Reason, actor, now), cancellationToken);

    public Task<Result> ReinstateAsync(Guid id, string actor, CancellationToken cancellationToken) =>
        ChangeAsync(id, (organization, parent, now) => organization.Reinstate(parent, actor, now), cancellationToken);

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
