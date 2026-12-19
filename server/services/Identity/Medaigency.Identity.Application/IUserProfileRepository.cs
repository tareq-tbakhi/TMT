using Medaigency.Identity.Domain;
using Medaigency.SharedKernel;

namespace Medaigency.Identity.Application;

public interface IUserProfileRepository : IReadRepository<UserProfile>, IWriteRepository<UserProfile>
{
    Task<UserProfile?> GetBySubjectAsync(string subject, CancellationToken cancellationToken);

    Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken);

    Task<IReadOnlyList<UserProfile>> ListByOrganizationAsync(Guid organizationId, CancellationToken cancellationToken);

    Task<int> CountByOrganizationAsync(Guid organizationId, CancellationToken cancellationToken);

    /// <summary>Enabled accounts whose end date is before <paramref name="today"/>, tracked for update.</summary>
    Task<IReadOnlyList<UserProfile>> ListExpiredAsync(DateOnly today, int limit, CancellationToken cancellationToken);

    Task<bool> AnyInTeamAsync(Guid teamId, CancellationToken cancellationToken);
}

public interface IFieldTeamRepository : IReadRepository<FieldTeam>, IWriteRepository<FieldTeam>
{
    /// <summary>The organisation's teams with how many members each has.</summary>
    Task<IReadOnlyList<(FieldTeam Team, int Members)>> ListByOrganizationAsync(Guid organizationId, CancellationToken cancellationToken);

    void Remove(FieldTeam team);
}
