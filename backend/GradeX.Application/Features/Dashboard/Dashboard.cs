using GradeX.Application.Common;
using GradeX.Application.Features.Audit;
using GradeX.Application.Features.Evaluation;
using GradeX.Domain.Scanning;
using GradeX.Domain.Academics;
using GradeX.Domain.Auditing;
using GradeX.Domain.Evaluation;
using GradeX.Domain.Identity;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Dashboard;

public sealed record RoleCountDto(string Role, int ActiveUsers);
/// <summary>Tone: good, warn, bad or info. Filter: the stage or status the figure counts, for a link to the list.</summary>
public sealed record WorkflowFigureDto(string Label, int Value, string Tone, string? Filter = null);
/// <summary>One step of the examination workflow. Figures is null when the caller may not see that step's work.</summary>
public sealed record WorkflowStepDto(int Number, string Key, string Title, string Description, IReadOnlyList<WorkflowFigureDto>? Figures);
public sealed record AccountSecurityDto(int LockedAccounts, int WithoutAuthenticator, int InactiveAccounts, int FailedSignInsLast24Hours);

/// <summary>
/// A null figure means the caller may not see it. It is never reported as zero, because "none" and "not for you" are
/// different statements.
/// </summary>
public sealed record DashboardDto(
    int? TotalUsers, int? ActiveUsers, int? ActiveExaminations, int? TotalCandidates, int? RegisteredSubjects, int? ApprovedBooks,
    IReadOnlyList<RoleCountDto>? UsersByRole, AccountSecurityDto? AccountSecurity,
    bool ActivitiesAreSystemWide, IReadOnlyList<AuditLogDto> RecentActivities, IReadOnlyList<WorkflowStepDto>? Workflow = null,
    FrontPages.FrontPageSummaryDto? FrontPages = null);

public sealed record GetDashboardQuery : IRequest<DashboardDto>;

internal sealed class GetDashboardHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider clock, ISender sender)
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
            total = await db.Users.CountAsync(u => u.DeletedAt == null, ct);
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
            byRole, security, seesAudit, activities, await WorkflowAsync(ct),
            currentUser.Permissions.Contains(Permissions.FrontPagesView) ? await sender.Send(new FrontPages.GetFrontPageSummaryQuery(), ct) : null);
    }

    /// <summary>
    /// The three steps in the order they must be done: the paper and its official answers first, then the answer books,
    /// then evaluation and approval. Shown to anyone who takes part in at least one of them.
    /// </summary>
    private async Task<IReadOnlyList<WorkflowStepDto>?> WorkflowAsync(CancellationToken ct)
    {
        bool Can(string permission) => currentUser.Permissions.Contains(permission);
        var papers = Can(Permissions.PapersView) || Can(Permissions.AnswerKeysView);
        var scanning = Can(Permissions.ScanningView);
        var evaluation = Can(Permissions.EvaluationsView);
        if (!papers && !scanning && !evaluation) return null;

        List<WorkflowFigureDto>? first = null, second = null, third = null;
        if (papers)
        {
            var open = db.Papers.Where(p => p.Examination.Status != ExaminationStatus.Completed && p.Examination.Status != ExaminationStatus.Cancelled);
            var approvedVersions = db.PaperVersions.Where(v => v.Status == DocumentStatus.Approved && open.Any(p => p.Id == v.PaperId));
            var total = await open.CountAsync(ct);
            var approvedPapers = await approvedVersions.Select(v => v.PaperId).Distinct().CountAsync(ct);
            var keys = await db.AnswerKeys.Where(k => k.Status == DocumentStatus.Approved && approvedVersions.Any(v => v.Id == k.PaperVersionId)).Select(k => k.PaperVersionId).Distinct().CountAsync(ct);
            var rubrics = await db.MarkingRubrics.Where(r => r.Status == DocumentStatus.Approved && approvedVersions.Any(v => v.Id == r.PaperVersionId)).Select(r => r.PaperVersionId).Distinct().CountAsync(ct);
            var toCheck = await db.AnswerKeyFiles.CountAsync(f => f.Status == AnswerKeyFileStatus.NeedsReview && f.AnswerKey.Status == DocumentStatus.Draft
                && f.Suggestions.Any(s => s.UsedAt == null), ct);
            first =
            [
                new("Question papers approved", approvedPapers, approvedPapers == total ? "good" : "warn"), new("Answer keys approved", keys, keys == total ? "good" : "warn"),
                new("Rubrics approved", rubrics, rubrics == total ? "good" : "warn"), new("Papers in open examinations", total, "info"),
                new("Uploaded answer files to check", toCheck, toCheck > 0 ? "warn" : "good")
            ];
        }
        if (scanning)
        {
            var books = db.AnswerBooks.Where(b => b.Batch.Examination.Status == ExaminationStatus.InProgress);
            var awaiting = await books.CountAsync(b => b.Status == AnswerBookStatus.AwaitingAnswerPages, ct);
            var ready = await books.CountAsync(b => b.Status == AnswerBookStatus.Approved || b.Status == AnswerBookStatus.ReadyForEvaluation, ct);
            var checking = await books.CountAsync(b => b.Status != AnswerBookStatus.AwaitingAnswerPages && b.Status != AnswerBookStatus.Approved
                && b.Status != AnswerBookStatus.ReadyForEvaluation && b.Status != AnswerBookStatus.Rejected, ct);
            var unmatched = await db.ScannedFiles.CountAsync(f => f.Status == ScannedFileStatus.Unmatched, ct);
            second =
            [
                new("Waiting for answer pages", awaiting, awaiting > 0 ? "warn" : "good", "awaitingAnswerPages"), new("Being checked", checking, checking > 0 ? "info" : "good"),
                new("Answer pages without a book", unmatched, unmatched > 0 ? "bad" : "good"), new("Approved for evaluation", ready, "good", "readyForEvaluation")
            ];
        }
        if (evaluation)
        {
            var stages = (await sender.Send(new GetEvaluationServiceQuery(), ct)).Stages.ToDictionary(s => s.Stage, s => s.Count);
            int Count(params EvaluationStage[] list) => list.Sum(s => stages.GetValueOrDefault(s));
            third =
            [
                new("Not evaluated yet", Count(EvaluationStage.NotEvaluated), "info", "notEvaluated"),
                new("With the AI or a reviewer", Count(EvaluationStage.Reading, EvaluationStage.MappingReview, EvaluationStage.AiMarking), "info"),
                new("Problems to correct", Count(EvaluationStage.Failed, EvaluationStage.NeedsCorrection, EvaluationStage.Returned), "bad"),
                new("Waiting for Physical Control", Count(EvaluationStage.AwaitingApproval, EvaluationStage.UnderReview), "warn", "awaitingApproval"),
                new("Approved, marks final", Count(EvaluationStage.Approved), "good", "approved")
            ];
        }
        return
        [
            new(1, "papers", "Question paper and official answers",
                "Upload the original question paper and the official answer key, set the marks per question and the rubric, and have them approved. Nothing can be scanned before.", first),
            new(2, "scanning", "Scan the answer books",
                "First scan each book's first page: serial number, barcode, roll number, name, date and subject are read from it. Then scan its answer pages, which join the book by their barcode.", second),
            new(3, "evaluation", "AI evaluation and Physical Control approval",
                "The AI marks the answers against the approved paper, key and rubric. After the automated checks, Physical Examination Control approves the marks, which then become final.", third)
        ];
    }
}
