namespace Medaigency.Identity.Application;

internal sealed class ProfileService(ICurrentUser currentUser, IUserProfileRepository profiles, IOrganizationDirectory organizations) : IProfileService
{
    public async Task<MyProfileDto> GetMyProfileAsync(CancellationToken cancellationToken)
    {
        var profile = await profiles.GetBySubjectAsync(currentUser.Subject, cancellationToken);
        var organization = profile is null ? null : await organizations.GetAsync(profile.OrganizationId, cancellationToken);
        return new MyProfileDto(currentUser.Subject, currentUser.Roles, profile?.OrganizationId, organization?.Name);
    }
}
