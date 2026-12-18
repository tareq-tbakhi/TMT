namespace Medaigency.Identity.Application;

public interface IProfileService
{
    Task<MyProfileDto> GetMyProfileAsync(CancellationToken cancellationToken);
}
