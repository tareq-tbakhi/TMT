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
        var service = Create(profile: null, directory);

        var profile = await service.GetMyProfileAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["crisis-coordinator"], profile.Roles);
        Assert.Null(profile.OrganizationName);
        Assert.Equal(0, directory.Calls);
    }

    [Fact]
    public async Task A_linked_user_gets_the_organisation_name_from_the_directory()
    {
        var organizationId = Guid.NewGuid();
        var service = Create(new UserProfile("user-1", organizationId), new FakeDirectory("Civil Defence"));

        var profile = await service.GetMyProfileAsync(TestContext.Current.CancellationToken);

        Assert.Equal(organizationId, profile.OrganizationId);
        Assert.Equal("Civil Defence", profile.OrganizationName);
    }

    private static IProfileService Create(UserProfile? profile, FakeDirectory directory) =>
        new ServiceCollection()
            .AddIdentityApplication()
            .AddSingleton<ICurrentUser>(new FakeUser())
            .AddSingleton<IUserProfileRepository>(new FakeProfiles(profile))
            .AddSingleton<IOrganizationDirectory>(directory)
            .BuildServiceProvider()
            .GetRequiredService<IProfileService>();

    private sealed class FakeUser : ICurrentUser
    {
        public string Subject => "user-1";

        public IReadOnlyCollection<string> Roles => ["crisis-coordinator"];
    }

    private sealed class FakeProfiles(UserProfile? profile) : IUserProfileRepository
    {
        public Task<UserProfile?> GetBySubjectAsync(string subject, CancellationToken cancellationToken) => Task.FromResult(profile);
    }

    private sealed class FakeDirectory(string? name = null) : IOrganizationDirectory
    {
        public int Calls { get; private set; }

        public Task<string?> GetOrganizationNameAsync(Guid organizationId, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(name);
        }
    }
}
