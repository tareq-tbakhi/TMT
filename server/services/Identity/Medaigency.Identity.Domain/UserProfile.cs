using Medaigency.SharedKernel;

namespace Medaigency.Identity.Domain;

/// <summary>Links a Keycloak user to the organisation they work for.</summary>
public sealed class UserProfile(string subject, Guid organizationId) : Entity
{
    /// <summary>The Keycloak user id (the token's "sub" claim).</summary>
    public string Subject { get; private set; } = subject;

    public Guid OrganizationId { get; private set; } = organizationId;
}
