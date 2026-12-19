using Medaigency.Identity.Application;
using Medaigency.Identity.Domain;
using Medaigency.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Medaigency.Identity.Infrastructure;

/// <summary>
/// Disables accounts the day after their end date (volunteers, partners), in Keycloak first and then here, every
/// 15 minutes, and takes them off the teams they lead. A run pages through every expired account, so an account that
/// keeps failing (a Keycloak outage for one user, say) never holds up the rest; the next run tries it again. With
/// several Identity instances each may run it: every step is idempotent, so the worst case is repeated calls.
/// </summary>
internal sealed partial class AccountExpiryJob(IServiceScopeFactory scopes, TimeProvider clock, ILogger<AccountExpiryJob> logger) : BackgroundService
{
    internal const int BatchSize = 100;
    private const int MaxBatchesPerRun = 50;
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, clock);
        do
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogRunFailed(logger, exception);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    internal async Task<int> RunOnceAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var (disabled, after) = (0, Guid.Empty);
        for (var batch = 0; batch < MaxBatchesPerRun; batch++)
        {
            // A scope per batch: a failed save leaves nothing behind for the next batch to trip over.
            await using var scope = scopes.CreateAsyncScope();
            var members = scope.ServiceProvider.GetRequiredService<IUserProfileRepository>();
            var teams = scope.ServiceProvider.GetRequiredService<IFieldTeamRepository>();
            var identityProvider = scope.ServiceProvider.GetRequiredService<IIdentityProvider>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var expired = await members.ListExpiredAsync(today, after, BatchSize, cancellationToken);
            var done = 0;
            foreach (var member in expired)
            {
                try
                {
                    await identityProvider.SetEnabledAsync(member.Subject, enabled: false, cancellationToken);
                    member.Expire(now);
                    foreach (var team in await teams.ListLedByAsync(member.Id, cancellationToken))
                    {
                        team.ClearLeader(UserProfile.ExpiryActor, now);
                    }

                    done++;
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    LogMemberFailed(logger, member.Id, exception);
                }
            }

            if (done > 0)
            {
                // Keycloak already refuses these accounts; if this save fails, the next run disables them here.
                await unitOfWork.SaveChangesAsync(cancellationToken);
                disabled += done;
            }

            if (expired.Count < BatchSize)
            {
                break;
            }

            after = expired[^1].Id;
        }

        if (disabled > 0)
        {
            LogDisabled(logger, disabled);
        }

        return disabled;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Disabled {Count} accounts past their end date.")]
    private static partial void LogDisabled(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not disable expired account {MemberId}; the next run tries again.")]
    private static partial void LogMemberFailed(ILogger logger, Guid memberId, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "The account expiry run failed.")]
    private static partial void LogRunFailed(ILogger logger, Exception exception);
}
