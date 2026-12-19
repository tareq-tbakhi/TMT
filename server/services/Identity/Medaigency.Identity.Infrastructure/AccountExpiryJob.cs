using Medaigency.Identity.Application;
using Medaigency.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Medaigency.Identity.Infrastructure;

/// <summary>
/// Disables accounts the day after their end date (volunteers, partners), in Keycloak first and then here, every
/// 15 minutes. One account failing does not stop the others; the next run tries again.
/// </summary>
internal sealed partial class AccountExpiryJob(IServiceScopeFactory scopes, TimeProvider clock, ILogger<AccountExpiryJob> logger) : BackgroundService
{
    private const int BatchSize = 100;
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
        await using var scope = scopes.CreateAsyncScope();
        var members = scope.ServiceProvider.GetRequiredService<IUserProfileRepository>();
        var identityProvider = scope.ServiceProvider.GetRequiredService<IIdentityProvider>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var now = clock.GetUtcNow();
        var disabled = 0;
        foreach (var member in await members.ListExpiredAsync(DateOnly.FromDateTime(now.UtcDateTime), BatchSize, cancellationToken))
        {
            try
            {
                await identityProvider.SetEnabledAsync(member.Subject, enabled: false, cancellationToken);
                member.Expire(now);
                await unitOfWork.SaveChangesAsync(cancellationToken);
                disabled++;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogMemberFailed(logger, member.Id, exception);
            }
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
