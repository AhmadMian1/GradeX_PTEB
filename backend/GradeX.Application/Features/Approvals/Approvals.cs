using FluentValidation;
using GradeX.Application.Common;
using GradeX.Application.Features.Marking;
using GradeX.Application.Features.Papers;
using GradeX.Application.Security;
using GradeX.Domain.Academics;
using GradeX.Domain.Auditing;
using GradeX.Domain.Identity;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Approvals;

/// <summary>Checks that the version is complete, then locks it until someone else approves or rejects it.</summary>
public sealed record SubmitDocumentCommand(DocumentKind Kind, int Id, byte[] RowVersion) : IRequest;
/// <summary>Takes a submitted version back for more changes.</summary>
public sealed record WithdrawDocumentCommand(DocumentKind Kind, int Id, byte[] RowVersion) : IRequest;
/// <summary>Returns a submitted version to its makers with a reason.</summary>
public sealed record RejectDocumentCommand(DocumentKind Kind, int Id, byte[] RowVersion, string Reason) : IRequest;

public sealed record DocumentEventDto(int Id, DocumentEventType Type, string UserName, DateTime OccurredAt, string Description, string? Comment);
/// <summary>IsOwnWork means the caller worked on this version and therefore cannot review it.</summary>
public sealed record DocumentHistoryDto(bool IsOwnWork, IReadOnlyList<DocumentEventDto> Events);
public sealed record GetDocumentHistoryQuery(DocumentKind Kind, int Id) : IRequest<DocumentHistoryDto>;

public sealed record PendingApprovalDto(DocumentKind Kind, int Id, int PaperId, int PaperVersionId, string PaperTitle, string SubjectCode, string ExaminationCode,
    int VersionNumber, DateTime? SubmittedAt, string? SubmittedByName, bool IsOwnWork);
/// <summary>Submitted versions of the kinds the caller may approve, longest waiting first.</summary>
public sealed record GetPendingApprovalsQuery(int Page = 1, int PageSize = 10) : IRequest<PagedResult<PendingApprovalDto>>, IPagedQuery;

internal sealed class RejectDocumentValidator : AbstractValidator<RejectDocumentCommand>
{
    public RejectDocumentValidator() => RuleFor(c => c.Reason).NotEmpty().WithMessage("Say what has to change.").MaximumLength(1000);
}

internal sealed class ApprovalHandlers(IApplicationDbContext db, ApprovalWorkflow workflow, MarkingSupport support, AuditService audit, ICurrentUser currentUser, TimeProvider clock) :
    IRequestHandler<SubmitDocumentCommand>, IRequestHandler<WithdrawDocumentCommand>, IRequestHandler<RejectDocumentCommand>,
    IRequestHandler<GetDocumentHistoryQuery, DocumentHistoryDto>, IRequestHandler<GetPendingApprovalsQuery, PagedResult<PendingApprovalDto>>
{
    private sealed record Loaded(VersionedDocument Document, string Name, Func<Task> EnsureReady);

    public async Task Handle(SubmitDocumentCommand c, CancellationToken ct)
    {
        var (document, name, ensureReady) = await LoadAsync(c.Kind, c.Id, ct);
        ApprovalWorkflow.EnsureDraft(document);
        document.EnsureUnchanged(c.RowVersion);
        await ensureReady();
        (document.Status, document.SubmittedAt, document.SubmittedBy) = (DocumentStatus.Submitted, clock.GetUtcNow().UtcDateTime, currentUser.RequireUserId());
        workflow.Record(document, DocumentEventType.Submitted, "Submitted for approval");
        audit.AddFor(document, AuditActions.Submitted(c.Kind.ToString()), $"Submitted {name} for approval.");
        await db.SaveChangesAsync(ct);
    }

    public async Task Handle(WithdrawDocumentCommand c, CancellationToken ct)
    {
        var (document, name, _) = await LoadAsync(c.Kind, c.Id, ct);
        if (document.Status != DocumentStatus.Submitted) throw new BusinessRuleException("This version is not waiting for approval.");
        document.EnsureUnchanged(c.RowVersion);
        ReturnToDraft(document);
        workflow.Record(document, DocumentEventType.Withdrawn, "Withdrawn from approval");
        audit.AddFor(document, AuditActions.Withdrawn(c.Kind.ToString()), $"Withdrew {name} from approval.");
        await db.SaveChangesAsync(ct);
    }

    public async Task Handle(RejectDocumentCommand c, CancellationToken ct)
    {
        var (document, name, _) = await LoadAsync(c.Kind, c.Id, ct);
        document.EnsureUnchanged(c.RowVersion);
        await workflow.EnsureCanReviewAsync(document, c.Kind, ct);
        ReturnToDraft(document);
        var reason = c.Reason.Trim();
        workflow.Record(document, DocumentEventType.Rejected, "Rejected", reason);
        audit.AddFor(document, AuditActions.Rejected(c.Kind.ToString()), $"Rejected {name}.", new { reason });
        await db.SaveChangesAsync(ct);
    }

    private static void ReturnToDraft(VersionedDocument document) =>
        (document.Status, document.SubmittedAt, document.SubmittedBy) = (DocumentStatus.Draft, null, null);

    public async Task<DocumentHistoryDto> Handle(GetDocumentHistoryQuery q, CancellationToken ct)
    {
        var events = await workflow.EventsOf(q.Kind, q.Id).AsNoTracking().OrderByDescending(e => e.Id)
            .Select(e => new DocumentEventDto(e.Id, e.Type, e.User.FullName, e.OccurredAt, e.Description, e.Comment)).ToListAsync(ct);
        return new DocumentHistoryDto(await workflow.IsOwnWorkAsync(q.Kind, q.Id, ct), events);
    }

    public async Task<PagedResult<PendingApprovalDto>> Handle(GetPendingApprovalsQuery q, CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        var may = currentUser.Permissions;
        var pending = new List<PendingApprovalDto>();

        // Nothing can be decided for a closed examination, or for marking that belongs to a replaced paper version.
        if (may.Contains(Permissions.PapersApprove))
            pending.AddRange(await db.PaperVersions.Where(d => d.Status == DocumentStatus.Submitted
                    && d.Paper.Examination.Status != ExaminationStatus.Completed && d.Paper.Examination.Status != ExaminationStatus.Cancelled)
                .Select(d => new PendingApprovalDto(DocumentKind.Paper, d.Id, d.PaperId, d.Id, d.Paper.Title, d.Paper.Subject.Code, d.Paper.Examination.Code, d.VersionNumber,
                    d.SubmittedAt, db.Users.Where(u => u.Id == d.SubmittedBy).Select(u => u.FullName).FirstOrDefault(),
                    d.Events.Any(e => e.UserId == userId && DocumentEvent.MakerTypes.Contains(e.Type)))).ToListAsync(ct));
        if (may.Contains(Permissions.AnswerKeysApprove))
            pending.AddRange(await db.AnswerKeys.Where(d => d.Status == DocumentStatus.Submitted && d.PaperVersion.Status == DocumentStatus.Approved
                    && d.PaperVersion.Paper.Examination.Status != ExaminationStatus.Completed && d.PaperVersion.Paper.Examination.Status != ExaminationStatus.Cancelled)
                .Select(d => new PendingApprovalDto(DocumentKind.AnswerKey, d.Id, d.PaperVersion.PaperId, d.PaperVersionId, d.PaperVersion.Paper.Title,
                    d.PaperVersion.Paper.Subject.Code, d.PaperVersion.Paper.Examination.Code, d.VersionNumber,
                    d.SubmittedAt, db.Users.Where(u => u.Id == d.SubmittedBy).Select(u => u.FullName).FirstOrDefault(),
                    d.Events.Any(e => e.UserId == userId && DocumentEvent.MakerTypes.Contains(e.Type)))).ToListAsync(ct));
        if (may.Contains(Permissions.RubricsApprove))
            pending.AddRange(await db.MarkingRubrics.Where(d => d.Status == DocumentStatus.Submitted && d.PaperVersion.Status == DocumentStatus.Approved
                    && d.PaperVersion.Paper.Examination.Status != ExaminationStatus.Completed && d.PaperVersion.Paper.Examination.Status != ExaminationStatus.Cancelled)
                .Select(d => new PendingApprovalDto(DocumentKind.Rubric, d.Id, d.PaperVersion.PaperId, d.PaperVersionId, d.PaperVersion.Paper.Title,
                    d.PaperVersion.Paper.Subject.Code, d.PaperVersion.Paper.Examination.Code, d.VersionNumber,
                    d.SubmittedAt, db.Users.Where(u => u.Id == d.SubmittedBy).Select(u => u.FullName).FirstOrDefault(),
                    d.Events.Any(e => e.UserId == userId && DocumentEvent.MakerTypes.Contains(e.Type)))).ToListAsync(ct));

        var items = pending.OrderBy(p => p.SubmittedAt).ThenBy(p => p.Kind).ThenBy(p => p.Id).Skip((q.Page - 1) * q.PageSize).Take(q.PageSize).ToList();
        return new PagedResult<PendingApprovalDto>(items, q.Page, q.PageSize, pending.Count);
    }

    private async Task<Loaded> LoadAsync(DocumentKind kind, int id, CancellationToken ct)
    {
        if (kind == DocumentKind.Paper)
        {
            var version = await db.PaperVersions.WithStructureAsync(id, ct) ?? throw new NotFoundException("Paper version");
            version.Paper.Examination.EnsureNotFinished();
            return new Loaded(version, $"version {version.VersionNumber} of {version.Paper.Title}", () => PaperVersionCommands.EnsureReadyAsync(db, version, ct));
        }
        if (kind == DocumentKind.AnswerKey)
        {
            var key = await db.AnswerKeys.Include(k => k.Items).FirstOrDefaultAsync(k => k.Id == id, ct) ?? throw new NotFoundException("Answer key");
            var paper = await support.LoadWritablePaperVersionAsync(key.PaperVersionId, ct);
            return new Loaded(key, $"answer key version {key.VersionNumber} for {paper.Paper.Title}", () => { AnswerKeyHandlers.EnsureComplete(key, paper); return Task.CompletedTask; });
        }
        var rubric = await db.MarkingRubrics.Include(r => r.Items).ThenInclude(i => i.Points).FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw new NotFoundException("Rubric");
        var owner = await support.LoadWritablePaperVersionAsync(rubric.PaperVersionId, ct);
        return new Loaded(rubric, $"rubric version {rubric.VersionNumber} for {owner.Paper.Title}", () => { RubricHandlers.EnsureComplete(rubric, owner); return Task.CompletedTask; });
    }
}
