using System.Security.Claims;
using Medaigency.Identity.Application;

namespace Medaigency.Identity.Api;

internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal User =>
        accessor.HttpContext?.User ?? throw new InvalidOperationException("There is no user on this request.");

    public string Subject =>
        User.FindFirstValue("sub") ?? throw new InvalidOperationException("The token has no subject.");

    public IReadOnlyCollection<string> Roles =>
        User.FindAll(ClaimTypes.Role).Select(claim => claim.Value).ToArray();
}
