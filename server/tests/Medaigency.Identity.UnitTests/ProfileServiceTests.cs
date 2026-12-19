using Medaigency.Identity.Application;
using Medaigency.Identity.Domain;
using Microsoft.Extensions.DependencyInjection;

namespace Medaigency.Identity.UnitTests;

public sealed class ProfileServiceTests
{
    [Fact]
    public async Task A_user_without_a_profile_gets_roles_but_no_organisation()
    {
        var directory = new FakeDirectory();
        var service = Create(new FakeProfiles(), directory);

        var profile = await service.GetMyProfileAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["crisis-coordinator"], profile.Roles);
        Assert.Null(profile.OrganizationName);
        Assert.Equal(0, directory.Calls);
    }

    [Fact]
    public async Task A_linked_user_gets_the_organisation_name_from_the_directory()
    {
        var organizationId = Guid.NewGuid();
        var profiles = new FakeProfiles();
        profiles.Add(UserProfile.Create("user-1", organizationId, "a@b.ps", "A", "B", new MemberDetails("crisis-coordinator", null, null, null, null), "admin", DateTimeOffset.UnixEpoch));
        var directory = new FakeDirectory();
        directory.Items[organizationId] = new OrganizationInfo(organizationId, "Civil Defence", "Agency", "Approved", [], [], true, 25, [], [], 0);

        var profile = await Create(profiles, directory).GetMyProfileAsync(TestContext.Current.CancellationToken);

        Assert.Equal(organizationId, profile.OrganizationId);
        Assert.Equal("Civil Defence", profile.OrganizationName);
    }

    private static IProfileService Create(FakeProfiles profiles, FakeDirectory directory) =>
        new ServiceCollection()
            .AddIdentityApplication()
            .AddSingleton<ICurrentUser>(new FakeUser("user-1", "crisis-coordinator"))
            .AddSingleton<IUserProfileRepository>(profiles)
            .AddSingleton<IOrganizationDirectory>(directory)
            .BuildServiceProvider()
            .GetRequiredService<IProfileService>();
}
