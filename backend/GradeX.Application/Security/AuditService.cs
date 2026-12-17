using System.Text.Json;
using GradeX.Application.Common;
using GradeX.Domain.Auditing;
using GradeX.Domain.Identity;

namespace GradeX.Application.Security;

/// <summary>
/// Adds audit rows to the current unit of work, so the action and its audit record commit together or not at all.
/// </summary>
public sealed class AuditService(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider clock)
{
    /// <param name="actor">Needed only before sign-in completes, when there is no current user yet.</param>
    public void Add(string action, string description, User? target = null, User? actor = null, string? actorName = null,
        string? entityType = null, string? entityId = null, object? details = null, bool succeeded = true)
    {
        db.AuditLogs.Add(new AuditLog
        {
            OccurredAt = clock.GetUtcNow().UtcDateTime,
            Action = action,
            Succeeded = succeeded,
            ActorUserId = actor?.Id ?? currentUser.UserId,
            ActorName = Truncate(actor?.Username ?? actorName ?? currentUser.Username, 100),
            TargetUserId = target?.Id,
            EntityType = entityType ?? (target is null ? null : nameof(User)),
            EntityId = entityId ?? target?.Id.ToString(),
            Description = Truncate(description, 500)!,
            Details = details is null ? null : JsonSerializer.Serialize(details, JsonSerializerOptions.Web),
            IpAddress = Truncate(currentUser.IpAddress, 45),
            UserAgent = Truncate(currentUser.UserAgent, 300)
        });
    }

    private static string? Truncate(string? value, int max) => value?.Length > max ? value[..max] : value;
}
