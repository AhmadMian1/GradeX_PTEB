using FluentValidation;
using GradeX.Application.Common;
using GradeX.Application.Features.Approvals;
using GradeX.Application.Features.Papers;
using GradeX.Application.Features.Users;
using GradeX.Application.Security;
using GradeX.Domain.Academics;
using GradeX.Domain.Auditing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Marking;

public sealed record AnswerDto(string ModelAnswer, IReadOnlyList<string> AcceptedAlternatives, IReadOnlyList<string> KeyPoints,
    decimal? NumericalAnswer, string? Unit, string? Solution, string? DiagramRequirements, string? PartialMarks, byte[] RowVersion)
{
    public static AnswerDto From(AnswerKeyItem i) => new(i.ModelAnswer, i.AcceptedAlternatives, i.KeyPoints, i.NumericalAnswer, i.Unit, i.Solution, i.DiagramRequirements, i.PartialMarks, i.RowVersion);
}
/// <summary>Issue says what is missing before the key can be approved.</summary>
public sealed record AnswerKeyRowDto(MarkableQuestionDto Question, AnswerDto? Answer, string? Issue);
public sealed record AnswerKeyDto(int Id, int PaperVersionId, int VersionNumber, DocumentStatus Status, IReadOnlyList<AnswerKeyRowDto> Rows, byte[] RowVersion);

public sealed record GetAnswerKeyVersionsQuery(int PaperVersionId) : IRequest<IReadOnlyList<VersionSummaryDto>>;
public sealed record GetAnswerKeyQuery(int Id) : IRequest<AnswerKeyDto>;
/// <summary>Starts a draft, copied from the approved key when there is one.</summary>
public sealed record CreateAnswerKeyCommand(int PaperVersionId) : IRequest<int>;
/// <summary>RowVersion is required when the question already has an answer.</summary>
public sealed record SaveAnswerCommand(int AnswerKeyId, int QuestionId, string ModelAnswer, IReadOnlyList<string>? AcceptedAlternatives,
    IReadOnlyList<string>? KeyPoints, decimal? NumericalAnswer, string? Unit, string? Solution, string? DiagramRequirements, byte[]? RowVersion = null,
    string? PartialMarks = null) : IRequest;
public sealed record ApproveAnswerKeyCommand(int Id, byte[] RowVersion, string? Comment = null) : IRequest;

internal sealed class SaveAnswerValidator : AbstractValidator<SaveAnswerCommand>
{
    public SaveAnswerValidator()
    {
        RuleFor(c => c.ModelAnswer).NotEmpty().MaximumLength(8000);
        RuleFor(c => c.AcceptedAlternatives).Must(BeShort).WithMessage("Use at most 50 entries of up to 1000 characters.");
        RuleFor(c => c.KeyPoints).Must(BeShort).WithMessage("Use at most 50 entries of up to 1000 characters.");
        RuleFor(c => c.NumericalAnswer).PrecisionScale(18, 6, true).WithMessage("Use at most 12 digits before and 6 after the decimal point.");
        RuleFor(c => c.Unit).MaximumLength(30);
        RuleFor(c => c.Solution).MaximumLength(8000);
        RuleFor(c => c.DiagramRequirements).MaximumLength(4000);
        RuleFor(c => c.PartialMarks).MaximumLength(4000);
    }
    internal static bool BeShort(IReadOnlyList<string>? values) => values is null || values.Count <= 50 && values.All(v => v?.Length <= 1000);
}

internal sealed class AnswerKeyHandlers(IApplicationDbContext db, MarkingSupport support, AuditService audit, ApprovalWorkflow workflow, TimeProvider clock) :
    IRequestHandler<GetAnswerKeyVersionsQuery, IReadOnlyList<VersionSummaryDto>>, IRequestHandler<GetAnswerKeyQuery, AnswerKeyDto>,
    IRequestHandler<CreateAnswerKeyCommand, int>, IRequestHandler<SaveAnswerCommand>, IRequestHandler<ApproveAnswerKeyCommand>
{
    public async Task<IReadOnlyList<VersionSummaryDto>> Handle(GetAnswerKeyVersionsQuery q, CancellationToken ct) =>
        await db.AnswerKeys.Where(k => k.PaperVersionId == q.PaperVersionId).SelectSummaries(db).ToListAsync(ct);

    public async Task<AnswerKeyDto> Handle(GetAnswerKeyQuery q, CancellationToken ct)
    {
        var key = await db.AnswerKeys.AsNoTracking().Include(k => k.Items).FirstOrDefaultAsync(k => k.Id == q.Id, ct) ?? throw new NotFoundException("Answer key");
        return ToDto(key, await support.LoadPaperVersionAsync(key.PaperVersionId, ct));
    }

    internal static AnswerKeyDto ToDto(AnswerKey key, PaperVersion paper)
    {
        var items = key.Items.ToDictionary(i => i.QuestionId);
        return new AnswerKeyDto(key.Id, key.PaperVersionId, key.VersionNumber, key.Status, [.. PaperRules.Leaves(paper).Select(question =>
        {
            var item = items.GetValueOrDefault(question.Id);
            return new AnswerKeyRowDto(MarkableQuestionDto.From(question), item is null ? null : AnswerDto.From(item), AnswerKeyItem.FindIssue(question, item));
        })], key.RowVersion);
    }

    public async Task<int> Handle(CreateAnswerKeyCommand c, CancellationToken ct)
    {
        var paper = await support.LoadWritablePaperVersionAsync(c.PaperVersionId, ct);
        var versions = await db.AnswerKeys.AsNoTracking().Include(k => k.Items).Where(k => k.PaperVersionId == c.PaperVersionId).ToListAsync(ct);
        if (versions.Any(k => k.Status == DocumentStatus.Submitted)) throw new ConflictException("A version is already waiting for approval.");
        if (versions.Any(k => k.Status == DocumentStatus.Draft)) throw new ConflictException("There is already a draft answer key. Edit that one.");

        var source = versions.FirstOrDefault(k => k.Status == DocumentStatus.Approved);
        var key = new AnswerKey { PaperVersionId = c.PaperVersionId, VersionNumber = versions.Select(k => k.VersionNumber).DefaultIfEmpty().Max() + 1 };
        foreach (var item in source?.Items ?? [])
        {
            var copy = MarkingCopies.Copy(item, null!);
            copy.QuestionId = item.QuestionId;
            key.Items.Add(copy);
        }
        workflow.Record(key, DocumentEventType.Created, source is null ? "Created" : $"Created from version {source.VersionNumber}");
        db.AnswerKeys.Add(key);
        await db.SaveNewAsync(audit, key, AuditActions.AnswerKeyCreated, $"Started answer key version {key.VersionNumber} for {paper.Paper.Title}.", null, ct);
        return key.Id;
    }

    public async Task Handle(SaveAnswerCommand c, CancellationToken ct)
    {
        var (key, paper) = await LoadDraftAsync(c.AnswerKeyId, ct);
        var question = MarkingSupport.FindLeaf(paper, c.QuestionId);
        var changes = "";
        var item = key.Items.FirstOrDefault(i => i.QuestionId == question.Id);
        if (item is null) key.Items.Add(item = new AnswerKeyItem { QuestionId = question.Id, ModelAnswer = "" });
        else
        {
            item.EnsureUnchanged(c.RowVersion);
            changes = ApprovalWorkflow.ChangedFields(("model answer", item.ModelAnswer, c.ModelAnswer.Trim()), ("alternatives", item.AcceptedAlternatives, c.AcceptedAlternatives.Clean()),
                ("key points", item.KeyPoints, c.KeyPoints.Clean()), ("numerical answer", item.NumericalAnswer, c.NumericalAnswer), ("unit", item.Unit, c.Unit.NullIfBlank()),
                ("solution", item.Solution, c.Solution.NullIfBlank()), ("diagram requirements", item.DiagramRequirements, c.DiagramRequirements.NullIfBlank()),
                ("partial marks", item.PartialMarks, c.PartialMarks.NullIfBlank()));
        }

        (item.ModelAnswer, item.AcceptedAlternatives, item.KeyPoints) = (c.ModelAnswer.Trim(), c.AcceptedAlternatives.Clean(), c.KeyPoints.Clean());
        (item.NumericalAnswer, item.Unit, item.Solution, item.DiagramRequirements) =
            (c.NumericalAnswer, c.Unit.NullIfBlank(), c.Solution.NullIfBlank(), c.DiagramRequirements.NullIfBlank());
        item.PartialMarks = c.PartialMarks.NullIfBlank();
        key.ContentUpdatedAt = clock.GetUtcNow().UtcDateTime;
        workflow.Record(key, DocumentEventType.Edited, $"Saved the answer to question {PaperRules.FullNumber(question)}{changes}");
        audit.AddFor(key, AuditActions.AnswerKeyUpdated, $"Saved the answer to question {PaperRules.FullNumber(question)} of {paper.Paper.Title}, key version {key.VersionNumber}.");
        await db.SaveChangesAsync(ct);
    }

    public async Task Handle(ApproveAnswerKeyCommand c, CancellationToken ct)
    {
        var (key, paper) = await LoadAsync(c.Id, ct);
        key.EnsureUnchanged(c.RowVersion);
        await workflow.EnsureCanReviewAsync(key, DocumentKind.AnswerKey, ct);
        EnsureComplete(key, paper);

        await db.InTransactionAsync(async () =>
        {
            var previous = await db.AnswerKeys.FirstOrDefaultAsync(k => k.PaperVersionId == key.PaperVersionId && k.Status == DocumentStatus.Approved, ct);
            if (previous is not null)
            {
                previous.Status = DocumentStatus.Superseded;
                await db.SaveChangesAsync(ct);
            }
            workflow.Approve(key, c.Comment);
            audit.AddFor(key, AuditActions.AnswerKeyApproved, $"Approved answer key version {key.VersionNumber} for {paper.Paper.Title}.", new { replaced = previous?.VersionNumber });
            await db.SaveChangesAsync(ct);
        }, ct);
    }

    internal static void EnsureComplete(AnswerKey key, PaperVersion paper)
    {
        if (ToDto(key, paper).Rows.FirstOrDefault(r => r.Issue is not null) is { } missing)
            throw new BusinessRuleException($"Question {missing.Question.Number} {missing.Issue}.");
    }

    private async Task<(AnswerKey, PaperVersion)> LoadDraftAsync(int id, CancellationToken ct)
    {
        var loaded = await LoadAsync(id, ct);
        ApprovalWorkflow.EnsureDraft(loaded.Item1);
        return loaded;
    }

    private async Task<(AnswerKey, PaperVersion)> LoadAsync(int id, CancellationToken ct)
    {
        var key = await db.AnswerKeys.Include(k => k.Items).FirstOrDefaultAsync(k => k.Id == id, ct) ?? throw new NotFoundException("Answer key");
        return (key, await support.LoadWritablePaperVersionAsync(key.PaperVersionId, ct));
    }
}
