using System.Net;
using System.Net.Http.Json;
using Medaigency.Identity.Api;
using Medaigency.Identity.Application;
using Medaigency.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace Medaigency.Api.IntegrationTests;

/// <summary>The role gate in front of the member endpoints. The organisation scope is tested in MemberServiceTests.</summary>
public sealed class MemberApiTests : IDisposable
{
    private static readonly string Organization = Guid.NewGuid().ToString();
    private readonly ServiceHost<IdentityEndpointsMarker> _host = new(services => services.AddSingleton<IMemberService>(new AllowAll()));

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("citizen", HttpStatusCode.Forbidden)]
    [InlineData("crisis-coordinator", HttpStatusCode.Forbidden)]
    [InlineData("eoc-supervisor", HttpStatusCode.OK)]
    [InlineData("org-admin", HttpStatusCode.OK)]
    [InlineData("system-admin", HttpStatusCode.OK)]
    public async Task Who_may_list_members(string? roles, HttpStatusCode expected) =>
        Assert.Equal(expected, (await _host.As(roles).GetAsync($"/users?organizationId={Organization}", Token)).StatusCode);

    [Theory]
    [InlineData("eoc-supervisor", HttpStatusCode.Forbidden)]
    [InlineData("hospital-coordinator", HttpStatusCode.Forbidden)]
    [InlineData("org-admin", HttpStatusCode.Created)]
    [InlineData("system-admin", HttpStatusCode.Created)]
    public async Task Who_may_add_members(string roles, HttpStatusCode expected)
    {
        var response = await _host.As(roles).PostAsJsonAsync("/users", new AddMemberCommand(Guid.Parse(Organization), "a@b.ps", "A", "B", "volunteer"), Token);

        Assert.Equal(expected, response.StatusCode);
        if (expected == HttpStatusCode.Created)
        {
            Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        }
    }

    [Theory]
    [InlineData("eoc-supervisor", HttpStatusCode.Forbidden)]
    [InlineData("org-admin", HttpStatusCode.OK)]
    public async Task Only_managers_see_the_roles_they_may_give(string roles, HttpStatusCode expected) =>
        Assert.Equal(expected, (await _host.As(roles).GetAsync($"/users/roles?organizationId={Organization}", Token)).StatusCode);

    [Theory]
    [InlineData("eoc-supervisor", HttpStatusCode.Forbidden)]
    [InlineData("org-admin", HttpStatusCode.NoContent)]
    public async Task Who_may_disable_members(string roles, HttpStatusCode expected) =>
        Assert.Equal(expected, (await _host.As(roles).PostAsync($"/users/{Guid.NewGuid()}/disable", null, Token)).StatusCode);

    public void Dispose() => _host.Dispose();

    private sealed class AllowAll : IMemberService
    {
        public Task<Result<IReadOnlyList<MemberDto>>> ListAsync(Guid organizationId, CancellationToken cancellationToken) =>
            Task.FromResult(Result<IReadOnlyList<MemberDto>>.Success([]));

        public Task<Result<IReadOnlyList<string>>> AssignableRolesAsync(Guid organizationId, CancellationToken cancellationToken) =>
            Task.FromResult(Result<IReadOnlyList<string>>.Success(["volunteer"]));

        public Task<Result<AddedMemberDto>> AddAsync(AddMemberCommand command, CancellationToken cancellationToken) =>
            Task.FromResult(Result<AddedMemberDto>.Success(new(
                new MemberDto(Guid.NewGuid(), command.OrganizationId, command.Email, command.FirstName, command.LastName, command.Role, false, DateTimeOffset.UnixEpoch),
                "one-time")));

        public Task<Result> SetDisabledAsync(Guid memberId, bool disabled, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success());
    }
}
