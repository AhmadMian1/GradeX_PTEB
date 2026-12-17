using GradeX.Application.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GradeX.Infrastructure.Security;

/// <summary>Once a day, deletes sessions and reset links that ended more than 30 days ago. Audit logs are never touched.</summary>
public sealed class SessionCleanupService(IServiceScopeFactory scopes, TimeProvider clock, ILogger<SessionCleanupService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromDays(1), clock);
        while (await timer.WaitForNextTickAsync(ct))
        {
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
                var cutoff = clock.GetUtcNow().UtcDateTime.AddDays(-30);
                var removed = await db.UserSessions.Where(s => s.ExpiresAt < cutoff).ExecuteDeleteAsync(ct);
                await db.PasswordResetTokens.Where(t => t.ExpiresAt < cutoff).ExecuteDeleteAsync(ct);
                logger.LogInformation("Removed {Count} expired sessions", removed);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Session cleanup failed; it will run again tomorrow");
            }
        }
    }
}
