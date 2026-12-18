namespace Medaigency.Identity.Application;

internal sealed class ProfileService(ICurrentUser currentUser, IUserProfileRepository profiles, IOrganizationDirectory organizations) : IProfileService
{
    public async Task<MyProfileDto> GetMyProfileAsync(CancellationToken cancellationToken)
    {
        var profile = await profiles.GetBySubjectAsync(currentUser.Subject, cancellationToken);
        var organizationName = profile is null
            ? null
            : await organizations.GetOrganizationNameAsync(profile.OrganizationId, cancellationToken);
        return new MyProfileDto(currentUser.Subject, currentUser.Roles, profile?.OrganizationId, organizationName);
    }
}
