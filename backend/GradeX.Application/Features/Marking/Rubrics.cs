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

/// <summary>One assessment criterion: what is assessed, the evidence expected, its marks, and whether part of them can be given.</summary>
public sealed record RubricPointDto(string Description, decimal Marks, string? Evidence = null, bool AllowsPartial = false);
public sealed record RubricRuleDto(IReadOnlyList<RubricPointDto> Points, string? PartialMarkingRules, string? ZeroMarkConditions, IReadOnlyList<string> AlternativeMethods,
    IReadOnlyList<string> CommonMistakes, decimal? NumericalTolerance, ToleranceType ToleranceType, byte[] RowVersion)
{
    public static RubricRuleDto From(RubricItem i) => new([.. i.Points.OrderBy(p => p.SortOrder).Select(p => new RubricPointDto(p.Description, p.Marks, p.Evidence, p.AllowsPartial))],
        i.PartialMarkingRules, i.ZeroMarkConditions, i.AlternativeMethods, i.CommonMistakes, i.NumericalTolerance, i.ToleranceType, i.RowVersion);
}
public sealed record RubricRowDto(MarkableQuestionDto Question, RubricRuleDto? Rule, string? Issue);
public sealed record RubricDto(int Id, int PaperVersionId, int VersionNumber, DocumentStatus Status, string? Instructions, IReadOnlyList<RubricRowDto> Rows, byte[] RowVersion);

public sealed record GetRubricVersionsQuery(int PaperVersionId) : IRequest<IReadOnlyList<VersionSummaryDto>>;
public sealed record GetRubricQuery(int Id) : IRequest<RubricDto>;
/// <summary>Starts a draft, copied from the approved rubric when there is one.</summary>
public sealed record CreateRubricCommand(int PaperVersionId) : IRequest<int>;
public sealed record SaveRubricRuleCommand(int RubricId, int QuestionId, IReadOnlyList<RubricPointDto> Points, string? PartialMarkingRules,
    IReadOnlyList<string>? AlternativeMethods, IReadOnlyList<string>? CommonMistakes, decimal? NumericalTolerance, ToleranceType ToleranceType = ToleranceType.Absolute,
    byte[]? RowVersion = null, string? ZeroMarkConditions = null) : IRequest;
/// <summary>Subject-specific marking instructions for the whole paper.</summary>
public sealed record SaveRubricInstructionsCommand(int Id, string? Instructions, byte[] RowVersion) : IRequest;
public sealed record ApproveRubricCommand(int Id, byte[] RowVersion, string? Comment = null) : IRequest;

internal sealed class SaveRubricRuleValidator : AbstractValidator<SaveRubricRuleCommand>
{
    public SaveRubricRuleValidator()
    {
        RuleFor(c => c.Points).NotEmpty().WithMessage("Add at least one marking point.");
        RuleFor(c => c.Points).Must(p => p.Count <= 50).When(c => c.Points is not null).WithMessage("Use at most 50 marking points.");
        RuleForEach(c => c.Points).ChildRules(p =>
        {
            p.RuleFor(x => x.Description).NotEmpty().MaximumLength(1000);
            p.RuleFor(x => x.Evidence).MaximumLength(1000);
            p.RuleFor(x => x.Marks).Marks();
        });
        RuleFor(c => c.PartialMarkingRules).MaximumLength(4000);
        RuleFor(c => c.ZeroMarkConditions).MaximumLength(2000);
        RuleFor(c => c.AlternativeMethods).Must(SaveAnswerValidator.BeShort).WithMessage("Use at most 50 entries of up to 1000 characters.");
        RuleFor(c => c.CommonMistakes).Must(SaveAnswerValidator.BeShort).WithMessage("Use at most 50 entries of up to 1000 characters.");
        RuleFor(c => c.NumericalTolerance).GreaterThanOrEqualTo(0).PrecisionScale(18, 6, true);
        RuleFor(c => c.NumericalTolerance).LessThanOrEqualTo(100).When(c => c.ToleranceType == ToleranceType.Percent).WithMessage("A percentage cannot exceed 100.");
        RuleFor(c => c.ToleranceType).IsInEnum();
    }
}

internal sealed class RubricHandlers(IApplicationDbContext db, MarkingSupport support, AuditService audit, ApprovalWorkflow workflow, TimeProvider clock) :
    IRequestHandler<GetRubricVersionsQuery, IReadOnlyList<VersionSummaryDto>>, IRequestHandler<GetRubricQuery, RubricDto>,
    IRequestHandler<CreateRubricCommand, int>, IRequestHandler<SaveRubricRuleCommand>, IRequestHandler<ApproveRubricCommand>, IRequestHandler<SaveRubricInstructionsCommand>
{
    public async Task Handle(SaveRubricInstructionsCommand c, CancellationToken ct)
    {
        var (rubric, paper) = await LoadDraftAsync(c.Id, ct);
        rubric.EnsureUnchanged(c.RowVersion);
        var instructions = c.Instructions.NullIfBlank();
        if (instructions?.Length > 4000) throw new BusinessRuleException("Use at most 4000 characters.");
        if (rubric.Instructions == instructions) return;
        rubric.Instructions = instructions;
        workflow.Record(rubric, DocumentEventType.Edited, "Saved the marking instructions");
        audit.AddFor(rubric, AuditActions.RubricUpdated, $"Saved the marking instructions of {paper.Paper.Title}, rubric version {rubric.VersionNumber}.");
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<VersionSummaryDto>> Handle(GetRubricVersionsQuery q, CancellationToken ct) =>
        await db.MarkingRubrics.Where(r => r.PaperVersionId == q.PaperVersionId).SelectSummaries(db).ToListAsync(ct);

    public async Task<RubricDto> Handle(GetRubricQuery q, CancellationToken ct)
    {
        var rubric = await db.MarkingRubrics.AsNoTracking().Include(r => r.Items).ThenInclude(i => i.Points).FirstOrDefaultAsync(r => r.Id == q.Id, ct)
            ?? throw new NotFoundException("Rubric");
        return ToDto(rubric, await support.LoadPaperVersionAsync(rubric.PaperVersionId, ct));
    }

    internal static RubricDto ToDto(MarkingRubric rubric, PaperVersion paper)
    {
        var items = rubric.Items.ToDictionary(i => i.QuestionId);
        return new RubricDto(rubric.Id, rubric.PaperVersionId, rubric.VersionNumber, rubric.Status, rubric.Instructions, [.. PaperRules.Leaves(paper).Select(question =>
        {
            var item = items.GetValueOrDefault(question.Id);
            return new RubricRowDto(MarkableQuestionDto.From(question), item is null ? null : RubricRuleDto.From(item), RubricItem.FindIssue(question, item));
        })], rubric.RowVersion);
    }

    public async Task<int> Handle(CreateRubricCommand c, CancellationToken ct)
    {
        var paper = await support.LoadWritablePaperVersionAsync(c.PaperVersionId, ct);
        var versions = await db.MarkingRubrics.AsNoTracking().Include(r => r.Items).ThenInclude(i => i.Points).Where(r => r.PaperVersionId == c.PaperVersionId).ToListAsync(ct);
        if (versions.Any(r => r.Status == DocumentStatus.Submitted)) throw new ConflictException("A version is already waiting for approval.");
        if (versions.Any(r => r.Status == DocumentStatus.Draft)) throw new ConflictException("There is already a draft rubric. Edit that one.");

        var source = versions.FirstOrDefault(r => r.Status == DocumentStatus.Approved);
        var rubric = new MarkingRubric { PaperVersionId = c.PaperVersionId, VersionNumber = versions.Select(r => r.VersionNumber).DefaultIfEmpty().Max() + 1, Instructions = source?.Instructions };
        foreach (var item in source?.Items ?? [])
        {
            var copy = MarkingCopies.Copy(item, null!);
            copy.QuestionId = item.QuestionId;
            rubric.Items.Add(copy);
        }
        workflow.Record(rubric, DocumentEventType.Created, source is null ? "Created" : $"Created from version {source.VersionNumber}");
        db.MarkingRubrics.Add(rubric);
        await db.SaveNewAsync(audit, rubric, AuditActions.RubricCreated, $"Started rubric version {rubric.VersionNumber} for {paper.Paper.Title}.", null, ct);
        return rubric.Id;
    }

    public async Task Handle(SaveRubricRuleCommand c, CancellationToken ct)
    {
        var (rubric, paper) = await LoadDraftAsync(c.RubricId, ct);
        var question = MarkingSupport.FindLeaf(paper, c.QuestionId);
        var sum = c.Points.Sum(p => p.Marks);
        if (sum > question.MaximumMarks)
            throw new BusinessRuleException($"The points add up to {sum:0.##} marks, but the question carries {question.MaximumMarks:0.##}.");

        var changes = "";
        var item = rubric.Items.FirstOrDefault(i => i.QuestionId == question.Id);
        if (item is null) rubric.Items.Add(item = new RubricItem { QuestionId = question.Id });
        else
        {
            item.EnsureUnchanged(c.RowVersion);
            changes = ApprovalWorkflow.ChangedFields(
                ("marking points", item.Points.OrderBy(p => p.SortOrder).Select(p => $"{p.Marks:0.##} {p.Description} {p.Evidence} {p.AllowsPartial}").ToList(), c.Points.Select(p => $"{p.Marks:0.##} {p.Description.Trim()} {p.Evidence.NullIfBlank()} {p.AllowsPartial}").ToList()),
                ("partial marking", item.PartialMarkingRules, c.PartialMarkingRules.NullIfBlank()), ("zero-mark conditions", item.ZeroMarkConditions, c.ZeroMarkConditions.NullIfBlank()), ("alternative methods", item.AlternativeMethods, c.AlternativeMethods.Clean()),
                ("common mistakes", item.CommonMistakes, c.CommonMistakes.Clean()), ("tolerance", (item.NumericalTolerance, item.ToleranceType), (c.NumericalTolerance, c.ToleranceType)));
        }

        (item.PartialMarkingRules, item.AlternativeMethods, item.CommonMistakes) = (c.PartialMarkingRules.NullIfBlank(), c.AlternativeMethods.Clean(), c.CommonMistakes.Clean());
        (item.NumericalTolerance, item.ToleranceType, item.ZeroMarkConditions) = (c.NumericalTolerance, c.ToleranceType, c.ZeroMarkConditions.NullIfBlank());
        item.Points.Clear();
        foreach (var (point, i) in c.Points.Select((p, i) => (p, i)))
            item.Points.Add(new RubricPoint { SortOrder = i + 1, Description = point.Description.Trim(), Evidence = point.Evidence.NullIfBlank(), Marks = point.Marks, AllowsPartial = point.AllowsPartial });
        // Points are separate rows, so mark the rule itself as changed for the concurrency check.
        rubric.ContentUpdatedAt = item.PointsUpdatedAt = clock.GetUtcNow().UtcDateTime;
        workflow.Record(rubric, DocumentEventType.Edited, $"Saved the marking rules of question {PaperRules.FullNumber(question)}{changes}");
        audit.AddFor(rubric, AuditActions.RubricUpdated, $"Saved the marking rules of question {PaperRules.FullNumber(question)} of {paper.Paper.Title}, rubric version {rubric.VersionNumber}.");
        await db.SaveChangesAsync(ct);
    }

    public async Task Handle(ApproveRubricCommand c, CancellationToken ct)
    {
        var (rubric, paper) = await LoadAsync(c.Id, ct);
        rubric.EnsureUnchanged(c.RowVersion);
        await workflow.EnsureCanReviewAsync(rubric, DocumentKind.Rubric, ct);
        EnsureComplete(rubric, paper);

        await db.InTransactionAsync(async () =>
        {
            var previous = await db.MarkingRubrics.FirstOrDefaultAsync(r => r.PaperVersionId == rubric.PaperVersionId && r.Status == DocumentStatus.Approved, ct);
            if (previous is not null)
            {
                previous.Status = DocumentStatus.Superseded;
                await db.SaveChangesAsync(ct);
            }
            workflow.Approve(rubric, c.Comment);
            audit.AddFor(rubric, AuditActions.RubricApproved, $"Approved rubric version {rubric.VersionNumber} for {paper.Paper.Title}.", new { replaced = previous?.VersionNumber });
            await db.SaveChangesAsync(ct);
        }, ct);
    }

    internal static void EnsureComplete(MarkingRubric rubric, PaperVersion paper)
    {
        if (ToDto(rubric, paper).Rows.FirstOrDefault(r => r.Issue is not null) is { } missing)
            throw new BusinessRuleException($"Question {missing.Question.Number} {missing.Issue}.");
    }

    private async Task<(MarkingRubric, PaperVersion)> LoadDraftAsync(int id, CancellationToken ct)
    {
        var loaded = await LoadAsync(id, ct);
        ApprovalWorkflow.EnsureDraft(loaded.Item1);
        return loaded;
    }

    private async Task<(MarkingRubric, PaperVersion)> LoadAsync(int id, CancellationToken ct)
    {
        var rubric = await db.MarkingRubrics.Include(r => r.Items).ThenInclude(i => i.Points).FirstOrDefaultAsync(r => r.Id == id, ct) ?? throw new NotFoundException("Rubric");
        return (rubric, await support.LoadWritablePaperVersionAsync(rubric.PaperVersionId, ct));
    }
}
