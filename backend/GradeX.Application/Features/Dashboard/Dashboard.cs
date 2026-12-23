using GradeX.Application.Common;
using GradeX.Application.Features.Audit;
using GradeX.Domain.Academics;
using GradeX.Domain.Auditing;
using GradeX.Domain.Evaluation;
using GradeX.Domain.Identity;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Dashboard;

public sealed record RoleCountDto(string Role, int ActiveUsers);
public sealed record AccountSecurityDto(int LockedAccounts, int WithoutAuthenticator, int InactiveAccounts, int FailedSignInsLast24Hours);

/// <summary>
/// A null figure means the caller may not see it. It is never reported as zero, because "none" and "not for you" are
/// different statements.
/// </summary>
public sealed record DashboardDto(
    int? TotalUsers, int? ActiveUsers, int? ActiveExaminations, int? TotalCandidates, int? RegisteredSubjects, int? ApprovedBooks,
    IReadOnlyList<RoleCountDto>? UsersByRole, AccountSecurityDto? AccountSecurity,
    bool ActivitiesAreSystemWide, IReadOnlyList<AuditLogDto> RecentActivities);

public sealed record GetDashboardQuery : IRequest<DashboardDto>;

internal sealed class GetDashboardHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider clock)
    : IRequestHandler<GetDashboardQuery, DashboardDto>
{
    public async Task<DashboardDto> Handle(GetDashboardQuery request, CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        var now = clock.GetUtcNow().UtcDateTime;
        var dayAgo = now.AddDays(-1);
        var seesAudit = currentUser.Permissions.Contains(Permissions.AuditLogsView);

        int? total = null, active = null;
        IReadOnlyList<RoleCountDto>? byRole = null;
        AccountSecurityDto? security = null;
        if (currentUser.Permissions.Contains(Permissions.UsersView))
        {
            total = await db.Users.CountAsync(ct);
            active = await db.Users.CountAsync(u => u.IsActive, ct);
            byRole = await db.Roles.Where(r => r.IsActive).OrderBy(r => r.Id)
                .Select(r => new RoleCountDto(r.Name, r.UserRoles.Count(ur => ur.User.IsActive))).ToListAsync(ct);
            security = new AccountSecurityDto(
                await db.Users.CountAsync(u => u.LockoutEndAt > now, ct),
                await db.Users.CountAsync(u => u.IsActive && !u.MfaEnabled, ct),
                total.Value - active.Value,
                await db.AuditLogs.CountAsync(a => a.Action == AuditActions.LoginFailed && a.OccurredAt >= dayAgo, ct));
        }

        async Task<int?> CountIf(string permission, IQueryable<int> ids) =>
            currentUser.Permissions.Contains(permission) ? await ids.CountAsync(ct) : null;
        var examinations = await CountIf(Permissions.ExaminationsView, db.Examinations
            .Where(e => e.Status == ExaminationStatus.Scheduled || e.Status == ExaminationStatus.InProgress).Select(e => e.Id));
        var candidates = await CountIf(Permissions.CandidatesView, db.Candidates.Where(c => c.IsActive).Select(c => c.Id));
        var subjects = await CountIf(Permissions.AcademicsView, db.Subjects.Where(s => s.IsActive).Select(s => s.Id));
        // Answer books whose marks Physical Examination Control approved.
        var approved = await CountIf(Permissions.EvaluationsView, db.MarkSheets.Where(s => s.Status == MarkSheetStatus.Submitted).Select(s => s.Id));
        var activities = await db.AuditLogs.AsNoTracking()
            .Where(a => seesAudit || a.ActorUserId == userId)
            .OrderByDescending(a => a.Id).Take(8).SelectDto(db).ToListAsync(ct);

        return new DashboardDto(total, active, examinations, candidates, subjects, approved,
            byRole, security, seesAudit, activities);
    }
}
