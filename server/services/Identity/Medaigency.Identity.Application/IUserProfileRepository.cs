using Medaigency.Identity.Domain;
using Medaigency.SharedKernel;

namespace Medaigency.Identity.Application;

public interface IUserProfileRepository : IReadRepository<UserProfile>, IWriteRepository<UserProfile>
{
    Task<UserProfile?> GetBySubjectAsync(string subject, CancellationToken cancellationToken);

    Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken);

    Task<IReadOnlyList<UserProfile>> ListByOrganizationAsync(Guid organizationId, CancellationToken cancellationToken);

    Task<int> CountByOrganizationAsync(Guid organizationId, CancellationToken cancellationToken);

    /// <summary>
    /// Enabled accounts whose end date is before <paramref name="today"/>, in id order after <paramref name="afterId"/>,
    /// tracked for update. Paging by id lets a run go past accounts that keep failing.
    /// </summary>
    Task<IReadOnlyList<UserProfile>> ListExpiredAsync(DateOnly today, Guid afterId, int limit, CancellationToken cancellationToken);

    /// <summary>Active members of the team: the ones dispatch can count on.</summary>
    Task<int> CountActiveInTeamAsync(Guid teamId, CancellationToken cancellationToken);

    /// <summary>Everyone in the team, disabled ones included, tracked for update.</summary>
    Task<IReadOnlyList<UserProfile>> ListInTeamAsync(Guid teamId, CancellationToken cancellationToken);
}

public interface IFieldTeamRepository : IReadRepository<FieldTeam>, IWriteRepository<FieldTeam>
{
    /// <summary>The organisation's teams with how many active members each has.</summary>
    Task<IReadOnlyList<(FieldTeam Team, int Members)>> ListByOrganizationAsync(Guid organizationId, CancellationToken cancellationToken);

    /// <summary>Teams the member leads, tracked for update.</summary>
    Task<IReadOnlyList<FieldTeam>> ListLedByAsync(Guid memberId, CancellationToken cancellationToken);

    void Remove(FieldTeam team);
}
