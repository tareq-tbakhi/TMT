namespace Medaigency.Identity.Application;

/// <summary>An organisation as Identity needs it: type and capabilities for role templates, status, and its place in the tree.</summary>
public sealed record OrganizationInfo(
    Guid Id, string Name, string Type, string Status, IReadOnlyList<Guid> AncestorIds, IReadOnlyList<string> Capabilities, bool ChainApproved,
    int MaxUsers, IReadOnlyList<string>? Coverage = null, IReadOnlyList<string>? FieldTeamTypes = null)
{
    /// <summary>The governorates and team types that bound the organisation's field teams.</summary>
    public Domain.OrganizationScope Scope => new(Coverage ?? [], FieldTeamTypes ?? []);

    /// <summary>Approved, and so is every organisation above it: a suspended parent freezes its units.</summary>
    public bool IsApproved => ChainApproved && Status == "Approved";

    /// <summary>True when this organisation is <paramref name="organizationId"/> or sits below it.</summary>
    public bool IsWithin(Guid organizationId) => Id == organizationId || AncestorIds.Contains(organizationId);
}

/// <summary>Port to the Organizations service. Implemented over gRPC in Infrastructure.</summary>
public interface IOrganizationDirectory
{
    /// <summary>Null when the organisation does not exist or the directory cannot answer.</summary>
    Task<OrganizationInfo?> GetAsync(Guid organizationId, CancellationToken cancellationToken);

    /// <summary>Codes of the active lookups of a kind, such as Skill; null when the directory cannot answer.</summary>
    Task<IReadOnlyList<string>?> ActiveLookupCodesAsync(string kind, CancellationToken cancellationToken);
}
