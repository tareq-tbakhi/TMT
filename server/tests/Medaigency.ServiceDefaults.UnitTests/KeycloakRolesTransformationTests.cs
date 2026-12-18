using System.Security.Claims;
using Medaigency.ServiceDefaults;

namespace Medaigency.ServiceDefaults.UnitTests;

public sealed class KeycloakRolesTransformationTests
{
    [Fact]
    public async Task Realm_roles_become_role_claims()
    {
        var principal = await Transform("""{"roles":["eoc-supervisor","volunteer"]}""");

        Assert.True(principal.IsInRole("eoc-supervisor"));
        Assert.True(principal.IsInRole("volunteer"));
    }

    [Theory]
    [InlineData("""{"roles":"eoc-supervisor"}""")]
    [InlineData("""{"roles":[1,{"name":"eoc-supervisor"}]}""")]
    [InlineData("""["eoc-supervisor"]""")]
    public async Task Malformed_realm_access_adds_no_roles(string realmAccess) =>
        Assert.DoesNotContain((await Transform(realmAccess)).Claims, claim => claim.Type == ClaimTypes.Role);

    [Fact]
    public async Task An_anonymous_principal_is_left_alone()
    {
        var anonymous = new ClaimsPrincipal(new ClaimsIdentity([new Claim("realm_access", """{"roles":["system-admin"]}""")]));

        Assert.False((await new KeycloakRolesTransformation().TransformAsync(anonymous)).IsInRole("system-admin"));
    }

    [Fact]
    public async Task Running_twice_does_not_duplicate_roles()
    {
        var transformation = new KeycloakRolesTransformation();
        var principal = await Transform("""{"roles":["volunteer"]}""");

        await transformation.TransformAsync(principal);

        Assert.Single(principal.Claims, claim => claim.Type == ClaimTypes.Role);
    }

    private static Task<ClaimsPrincipal> Transform(string realmAccess) =>
        new KeycloakRolesTransformation().TransformAsync(
            new ClaimsPrincipal(new ClaimsIdentity([new Claim("realm_access", realmAccess)], authenticationType: "Bearer")));
}
