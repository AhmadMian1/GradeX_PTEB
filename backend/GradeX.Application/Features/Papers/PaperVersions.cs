using FluentValidation;
using GradeX.Application.Common;
using GradeX.Application.Features.Approvals;
using GradeX.Application.Features.Users;
using GradeX.Application.Security;
using GradeX.Domain.Academics;
using GradeX.Domain.Auditing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Papers;

/// <summary>SourcePage and Confidence are set for questions read from the original; ReviewReason says why a person must compare it.</summary>
public sealed record QuestionDto(int Id, string Number, string FullNumber, string Text, AnswerType AnswerType, decimal MaximumMarks, bool IsCompulsory,
    string? ChoiceGroup, int? AttemptCount, string? AttemptRule, int SortOrder, int? SourcePage, decimal? Confidence, string? ReviewReason,
    IReadOnlyList<QuestionDto> Children, byte[] RowVersion)
{
    public static QuestionDto From(Question q) => new(q.Id, q.Number, PaperRules.FullNumber(q), q.Text, q.AnswerType, q.MaximumMarks, q.IsCompulsory,
        q.ChoiceGroup, q.AttemptCount, q.Children.Count == 0 ? null : PaperRules.DescribeRule(q.AttemptCount, [.. q.Children]), q.SortOrder,
        q.SourcePage, q.Confidence, q.ReviewReason, [.. q.Children.OrderBy(c => c.SortOrder).ThenBy(c => c.Id).Select(From)], q.RowVersion);
}
public sealed record PaperPartDto(int Id, int SortOrder, string Title, string? Instructions, decimal MaximumMarks, int? AttemptCount, string AttemptRule,
    IReadOnlyList<QuestionDto> Questions, byte[] RowVersion);
/// <summary>Issues must be empty before the structure can be confirmed and the version submitted.</summary>
public sealed record PaperVersionDto(int Id, int PaperId, int VersionNumber, DocumentStatus Status, decimal TotalMarks, int DurationMinutes, string? Instructions,
    int? SourceUploadId, string? SourceFileName, int SourcePageCount, DateTime? StructureConfirmedAt, string? StructureConfirmedByName, int QuestionsToReview,
    IReadOnlyList<PaperPartDto> Parts, IReadOnlyList<string> Issues, byte[] RowVersion);

public sealed record GetPaperVersionQuery(int Id) : IRequest<PaperVersionDto>;
/// <summary>Starts a new draft from the latest version, carrying over the answer key and rubric as drafts.</summary>
public sealed record CreatePaperVersionCommand(int PaperId) : IRequest<int>;
public sealed record UpdatePaperVersionCommand(int Id, decimal TotalMarks, string? Instructions, byte[] RowVersion, int? DurationMinutes = null) : IRequest;
public sealed record ApprovePaperVersionCommand(int Id, byte[] RowVersion, string? Comment = null) : IRequest;
/// <summary>Replaces the parts and questions of a draft with those read from its original paper. Each one then needs review.</summary>
public sealed record ExtractQuestionsCommand(int Id, byte[] RowVersion) : IRequest<int>;
/// <summary>Records that a person compared a flagged question with the original.</summary>
public sealed record VerifyQuestionCommand(int Id, byte[] RowVersion) : IRequest;
/// <summary>Confirms that the parts and questions match the original. Any later change clears this.</summary>
public sealed record ConfirmStructureCommand(int Id, byte[] RowVersion) : IRequest;

public sealed record SavePartCommand(int? Id, int PaperVersionId, string Title, string? Instructions, decimal MaximumMarks, int? AttemptCount,
    int? SortOrder = null, byte[]? RowVersion = null) : IRequest<int>;
public sealed record DeletePartCommand(int Id) : IRequest;
/// <summary>Count adds several similar questions at once, numbered upwards from Number. The texts are then edited one by one.</summary>
public sealed record SaveQuestionCommand(int? Id, int PartId, int? ParentId, string Number, string Text, AnswerType AnswerType, decimal MaximumMarks,
    bool IsCompulsory, string? ChoiceGroup, int? AttemptCount, int? SortOrder = null, int Count = 1, byte[]? RowVersion = null) : IRequest<int>;
public sealed record DeleteQuestionCommand(int Id) : IRequest;

internal sealed class UpdatePaperVersionValidator : AbstractValidator<UpdatePaperVersionCommand>
{
    public UpdatePaperVersionValidator()
    {
        RuleFor(c => c.TotalMarks).Marks();
        RuleFor(c => c.Instructions).MaximumLength(4000);
        RuleFor(c => c.DurationMinutes).InclusiveBetween(10, 600).WithMessage("The duration must be between 10 and 600 minutes.");
    }
}
internal sealed class SavePartValidator : AbstractValidator<SavePartCommand>
{
    public SavePartValidator()
    {
        RuleFor(c => c.Title).NotEmpty().MaximumLength(200);
        RuleFor(c => c.Instructions).MaximumLength(2000);
        RuleFor(c => c.MaximumMarks).Marks();
        RuleFor(c => c.AttemptCount).GreaterThan(0).WithMessage("Enter how many to attempt, or leave it empty for all.");
    }
}
internal sealed class SaveQuestionValidator : AbstractValidator<SaveQuestionCommand>
{
    public SaveQuestionValidator()
    {
        RuleFor(c => c.Number).NotEmpty().MaximumLength(10);
        RuleFor(c => c.Text).NotEmpty().MaximumLength(4000);
        RuleFor(c => c.AnswerType).IsInEnum();
        RuleFor(c => c.MaximumMarks).Marks();
        RuleFor(c => c.ChoiceGroup).MaximumLength(20);
        RuleFor(c => c.AttemptCount).GreaterThan(0).WithMessage("Enter how many to attempt, or leave it empty for all.");
        RuleFor(c => c.Count).InclusiveBetween(1, 50);
        RuleFor(c => c.Number).Must(n => int.TryParse(n, out _) || n.Trim() is [>= 'a' and <= 'z'] or [>= 'A' and <= 'Z']).When(c => c.Count > 1 && c.Number is not null)
            .WithMessage("To add several questions, start from a number or a single letter.");
    }
}

/// <summary>Loads a version with its parts and the full question tree.</summary>
public static class PaperVersionLoader
{
    public static Task<PaperVersion?> WithStructureAsync(this IQueryable<PaperVersion> versions, int id, CancellationToken ct) =>
        versions.Include(v => v.Paper).ThenInclude(p => p.Examination).Include(v => v.SourceUpload).Include(v => v.Parts).ThenInclude(p => p.Questions).FirstOrDefaultAsync(v => v.Id == id, ct);

    public static PaperVersionDto ToDto(this PaperVersion v, string? confirmedBy = null) => new(v.Id, v.PaperId, v.VersionNumber, v.Status, v.TotalMarks, v.DurationMinutes, v.Instructions,
        v.SourceUploadId, v.SourceUpload?.FileName, v.SourceUpload?.PageCount ?? 0, v.StructureConfirmedAt, confirmedBy,
        v.Parts.SelectMany(p => p.Questions).Count(q => q.ReviewReason is not null),
        [.. v.Parts.OrderBy(p => p.SortOrder).ThenBy(p => p.Id).Select(p =>
        {
            var roots = PaperRules.Roots(p).ToList();
            return new PaperPartDto(p.Id, p.SortOrder, p.Title, p.Instructions, p.MaximumMarks, p.AttemptCount,
                PaperRules.DescribeRule(p.AttemptCount, roots), [.. roots.Select(QuestionDto.From)], p.RowVersion);
        })],
        v.Status is DocumentStatus.Draft or DocumentStatus.Submitted ? PaperRules.FindIssues(v) : [], v.RowVersion);
}

internal sealed class GetPaperVersionHandler(IApplicationDbContext db) : IRequestHandler<GetPaperVersionQuery, PaperVersionDto>
{
    public async Task<PaperVersionDto> Handle(GetPaperVersionQuery request, CancellationToken ct)
    {
        var version = await db.PaperVersions.AsNoTrackingWithIdentityResolution().WithStructureAsync(request.Id, ct) ?? throw new NotFoundException("Paper version");
        var confirmedBy = version.StructureConfirmedBy is { } id ? await db.Users.Where(u => u.Id == id).Select(u => u.FullName).FirstOrDefaultAsync(ct) : null;
        return version.ToDto(confirmedBy);
    }
}

internal sealed class PaperVersionCommands(IApplicationDbContext db, AuditService audit, ApprovalWorkflow workflow, TimeProvider clock, ICurrentUser currentUser, IPaperInterpreter interpreter) :
    IRequestHandler<CreatePaperVersionCommand, int>, IRequestHandler<UpdatePaperVersionCommand>, IRequestHandler<ApprovePaperVersionCommand>,
    IRequestHandler<ExtractQuestionsCommand, int>, IRequestHandler<VerifyQuestionCommand>, IRequestHandler<ConfirmStructureCommand>,
    IRequestHandler<SavePartCommand, int>, IRequestHandler<DeletePartCommand>,
    IRequestHandler<SaveQuestionCommand, int>, IRequestHandler<DeleteQuestionCommand>
{
    public async Task<int> Handle(CreatePaperVersionCommand c, CancellationToken ct)
    {
        var latestId = await db.PaperVersions.Where(v => v.PaperId == c.PaperId).OrderByDescending(v => v.VersionNumber).Select(v => (int?)v.Id)
            .FirstOrDefaultAsync(ct) ?? throw new NotFoundException("Paper");
        var source = (await db.PaperVersions.AsNoTrackingWithIdentityResolution().WithStructureAsync(latestId, ct))!;
        source.Paper.Examination.EnsureNotFinished();
        if (source.Status == DocumentStatus.Draft) throw new BusinessRuleException($"Version {source.VersionNumber} is still a draft. Edit it instead.");
        if (source.Status == DocumentStatus.Submitted) throw new BusinessRuleException($"Version {source.VersionNumber} is waiting for approval. Withdraw it to make changes.");

        var copies = new Dictionary<int, Question>();
        Question Copy(Question q, PaperPart part, Question? parent)
        {
            var copy = new Question
            {
                Part = part, Parent = parent, SortOrder = q.SortOrder, Number = q.Number, Text = q.Text, AnswerType = q.AnswerType,
                MaximumMarks = q.MaximumMarks, IsCompulsory = q.IsCompulsory, ChoiceGroup = q.ChoiceGroup, AttemptCount = q.AttemptCount,
                SourcePage = q.SourcePage, Confidence = q.Confidence, ReviewReason = q.ReviewReason
            };
            part.Questions.Add(copy);
            copies.Add(q.Id, copy);
            foreach (var child in q.Children.OrderBy(x => x.SortOrder)) Copy(child, part, copy);
            return copy;
        }
        var version = new PaperVersion
        {
            PaperId = source.PaperId, VersionNumber = source.VersionNumber + 1, TotalMarks = source.TotalMarks, DurationMinutes = source.DurationMinutes,
            Instructions = source.Instructions, SourceUploadId = source.SourceUploadId
        };
        foreach (var p in source.Parts.OrderBy(p => p.SortOrder))
        {
            var part = new PaperPart { SortOrder = p.SortOrder, Title = p.Title, Instructions = p.Instructions, MaximumMarks = p.MaximumMarks, AttemptCount = p.AttemptCount };
            foreach (var root in PaperRules.Roots(p)) Copy(root, part, null);
            version.Parts.Add(part);
        }
        workflow.Record(version, DocumentEventType.Created, $"Created from version {source.VersionNumber}");
        db.PaperVersions.Add(version);

        var key = await db.AnswerKeys.AsNoTracking().Include(k => k.Items).Where(k => k.PaperVersionId == source.Id && k.Status == DocumentStatus.Approved).FirstOrDefaultAsync(ct);
        if (key is not null)
        {
            var copy = new AnswerKey { PaperVersion = version, VersionNumber = 1, Items = [.. key.Items.Select(i => MarkingCopies.Copy(i, copies[i.QuestionId]))] };
            workflow.Record(copy, DocumentEventType.Created, $"Copied from paper version {source.VersionNumber}");
            db.AnswerKeys.Add(copy);
        }
        var rubric = await db.MarkingRubrics.AsNoTracking().Include(r => r.Items).ThenInclude(i => i.Points)
            .Where(r => r.PaperVersionId == source.Id && r.Status == DocumentStatus.Approved).FirstOrDefaultAsync(ct);
        if (rubric is not null)
        {
            var copy = new MarkingRubric { PaperVersion = version, VersionNumber = 1, Items = [.. rubric.Items.Select(i => MarkingCopies.Copy(i, copies[i.QuestionId]))] };
            workflow.Record(copy, DocumentEventType.Created, $"Copied from paper version {source.VersionNumber}");
            db.MarkingRubrics.Add(copy);
        }

        await db.SaveNewAsync(audit, version, AuditActions.PaperVersionCreated, $"Started version {version.VersionNumber} of {source.Paper.Title}.", null, ct);
        return version.Id;
    }

    public async Task Handle(UpdatePaperVersionCommand c, CancellationToken ct)
    {
        var version = await LoadDraftAsync(c.Id, ct);
        version.EnsureUnchanged(c.RowVersion);
        var before = new { version.TotalMarks, version.DurationMinutes, version.Instructions };
        (version.TotalMarks, version.DurationMinutes, version.Instructions) = (c.TotalMarks, c.DurationMinutes ?? version.DurationMinutes, c.Instructions.NullIfBlank());
        if (version.TotalMarks != before.TotalMarks) (version.StructureConfirmedAt, version.StructureConfirmedBy) = (null, null);
        // Until a version is approved, the paper shows the duration of its draft.
        if (!await db.PaperVersions.AnyAsync(v => v.PaperId == version.PaperId && v.Status == DocumentStatus.Approved, ct)) version.Paper.DurationMinutes = version.DurationMinutes;
        workflow.Record(version, DocumentEventType.Edited, "Edited the paper" + ApprovalWorkflow.ChangedFields(
            ("total marks", before.TotalMarks, version.TotalMarks), ("duration", before.DurationMinutes, version.DurationMinutes), ("instructions", before.Instructions, version.Instructions)));
        audit.AddFor(version, AuditActions.PaperVersionUpdated, $"Updated version {version.VersionNumber} of {version.Paper.Title}.",
            new { before, after = new { version.TotalMarks, version.DurationMinutes, version.Instructions } });
        await db.SaveChangesAsync(ct);
    }

    public async Task Handle(ApprovePaperVersionCommand c, CancellationToken ct)
    {
        var version = await LoadAsync(c.Id, ct);
        version.EnsureUnchanged(c.RowVersion);
        await workflow.EnsureCanReviewAsync(version, DocumentKind.Paper, ct);
        await EnsureReadyAsync(db, version, ct);
        var paper = version.Paper;

        await db.InTransactionAsync(async () =>
        {
            // Saved first, because only one version may be approved at a time.
            var previous = await db.PaperVersions.FirstOrDefaultAsync(v => v.PaperId == paper.Id && v.Status == DocumentStatus.Approved, ct);
            if (previous is not null)
            {
                previous.Status = DocumentStatus.Superseded;
                await db.SaveChangesAsync(ct);
                // Examiners follow the paper to its new version; finished work stays with the version it was done on.
                foreach (var assignment in await db.ExaminerAssignments.Where(a => a.PaperVersionId == previous.Id
                    && (a.Status == AssignmentStatus.Assigned || a.Status == AssignmentStatus.InProgress)).ToListAsync(ct))
                    assignment.PaperVersionId = version.Id;
            }
            workflow.Approve(version, c.Comment);
            paper.DurationMinutes = version.DurationMinutes;
            await PaperSlots.EnsureFreeAsync(db, paper, paper.Examination, ct);
            audit.AddFor(version, AuditActions.PaperApproved, $"Approved version {version.VersionNumber} of {paper.Title}.", new { replaced = previous?.VersionNumber });
            await db.SaveChangesAsync(ct);
        }, ct);
    }

    /// <summary>The marks and attempt rules add up, and the papers of the subject stay within its marks.</summary>
    internal static async Task EnsureReadyAsync(IApplicationDbContext db, PaperVersion version, CancellationToken ct)
    {
        var issues = PaperRules.FindIssues(version);
        if (issues.Count > 0) throw new BusinessRuleException($"This version is not ready. {issues[0]}");
        if (version.SourceUploadId is null) throw new BusinessRuleException("Upload and verify the official question paper first.");
        if (version.StructureConfirmedAt is null) throw new BusinessRuleException("Compare the questions with the original and confirm the question structure first.");

        var paper = version.Paper;
        var maximum = await db.ExaminationSubjects.Where(s => s.ExaminationId == paper.ExaminationId && s.SubjectId == paper.SubjectId).Select(s => s.MaximumMarks).FirstAsync(ct);
        var others = await db.PaperVersions.Where(v => v.Paper.ExaminationId == paper.ExaminationId && v.Paper.SubjectId == paper.SubjectId
            && v.PaperId != paper.Id && v.Status == DocumentStatus.Approved).SumAsync(v => v.TotalMarks, ct);
        if (others + version.TotalMarks > maximum)
            throw new BusinessRuleException($"The papers of this subject would total {others + version.TotalMarks:0.##} marks, but the subject carries {maximum:0.##}.");
    }

    public async Task<int> Handle(ExtractQuestionsCommand c, CancellationToken ct)
    {
        var version = await LoadDraftAsync(c.Id, ct);
        version.EnsureUnchanged(c.RowVersion);
        var text = version.SourceUploadId is { } uploadId
            ? await db.PaperExtractions.Where(e => e.PaperUploadId == uploadId && e.Status == ExtractionStatus.Completed).OrderByDescending(e => e.Id).Select(e => e.Text).FirstOrDefaultAsync(ct)
            : throw new BusinessRuleException("This version has no verified original paper to read questions from.");
        if (text is null) throw new BusinessRuleException("No text could be read from the original. Enter the questions by hand.");
        var parts = interpreter.ReadQuestions(System.Text.Json.JsonSerializer.Deserialize<DocumentText>(text)!);
        if (parts.Count == 0) throw new BusinessRuleException("No questions were recognized on the original. Enter them by hand.");

        foreach (var part in version.Parts.ToList())
        {
            await RemoveQuestionsAsync([.. part.Questions], ct);
            db.PaperParts.Remove(part);
        }
        var count = 0;
        Question Build(ReadQuestion q, PaperPart part, Question? parent, int order)
        {
            count++;
            var question = new Question
            {
                Part = part, Parent = parent, SortOrder = order, Number = q.Number, Text = q.Text, AnswerType = q.AnswerType, MaximumMarks = q.Marks, IsCompulsory = q.IsCompulsory,
                ChoiceGroup = q.ChoiceGroup, AttemptCount = q.AttemptCount, SourcePage = q.Page, Confidence = Math.Round((decimal)q.Confidence, 3), ReviewReason = q.ReviewReason
            };
            part.Questions.Add(question);
            foreach (var (child, i) in q.Children.Select((x, i) => (x, i))) question.Children.Add(Build(child, part, question, i + 1));
            return question;
        }
        foreach (var (read, i) in parts.Select((x, i) => (x, i)))
        {
            var part = new PaperPart { SortOrder = i + 1, Title = read.Title, Instructions = read.Instructions, MaximumMarks = read.Marks, AttemptCount = read.AttemptCount };
            foreach (var (q, j) in read.Questions.Select((x, j) => (x, j))) Build(q, part, null, j + 1);
            version.Parts.Add(part);
        }
        version.ContentUpdatedAt = clock.GetUtcNow().UtcDateTime;
        (version.StructureConfirmedAt, version.StructureConfirmedBy) = (null, null);
        workflow.Record(version, DocumentEventType.Edited, $"Read {count} questions in {parts.Count} parts from the original");
        audit.AddFor(version, AuditActions.PaperQuestionsExtracted, $"Read the questions of version {version.VersionNumber} of {version.Paper.Title} from the original.", new { parts = parts.Count, questions = count });
        await db.SaveChangesAsync(ct);
        return count;
    }

    public async Task Handle(VerifyQuestionCommand c, CancellationToken ct)
    {
        var version = await LoadDraftAsync(await db.Questions.Where(q => q.Id == c.Id).Select(q => q.Part.PaperVersionId).FirstOrDefaultAsync(ct), ct);
        var question = version.Parts.SelectMany(p => p.Questions).First(q => q.Id == c.Id);
        question.EnsureUnchanged(c.RowVersion);
        if (question.ReviewReason is null) return;
        question.ReviewReason = null;
        await SaveStructureAsync(version, $"Checked question {PaperRules.FullNumber(question)} against the original", ct);
    }

    public async Task Handle(ConfirmStructureCommand c, CancellationToken ct)
    {
        var version = await LoadDraftAsync(c.Id, ct);
        version.EnsureUnchanged(c.RowVersion);
        if (version.SourceUploadId is null) throw new BusinessRuleException("Upload and verify the official question paper first, so the questions can be compared with it.");
        if (PaperRules.FindIssues(version) is [var first, ..]) throw new BusinessRuleException($"The structure is not consistent yet. {first}");
        if (version.Parts.SelectMany(p => p.Questions).OrderBy(q => q.Part.SortOrder).ThenBy(q => q.SortOrder).FirstOrDefault(q => q.ReviewReason is not null) is { } flagged)
            throw new BusinessRuleException($"Question {PaperRules.FullNumber(flagged)} still needs review: {flagged.ReviewReason}");
        (version.StructureConfirmedAt, version.StructureConfirmedBy) = (clock.GetUtcNow().UtcDateTime, currentUser.RequireUserId());
        workflow.Record(version, DocumentEventType.Edited, "Confirmed the question structure against the original");
        audit.AddFor(version, AuditActions.PaperStructureConfirmed, $"Confirmed the question structure of version {version.VersionNumber} of {version.Paper.Title}.");
        await db.SaveChangesAsync(ct);
    }

    public async Task<int> Handle(SavePartCommand c, CancellationToken ct)
    {
        PaperVersion version;
        PaperPart part;
        if (c.Id is null)
        {
            version = await LoadDraftAsync(c.PaperVersionId, ct);
            part = new PaperPart { Title = "", SortOrder = version.Parts.Select(p => p.SortOrder).DefaultIfEmpty().Max() + 1 };
            version.Parts.Add(part);
        }
        else
        {
            version = await LoadDraftAsync(await db.PaperParts.Where(p => p.Id == c.Id).Select(p => p.PaperVersionId).FirstOrDefaultAsync(ct), ct);
            part = version.Parts.First(p => p.Id == c.Id);
            part.EnsureUnchanged(c.RowVersion);
        }
        var changes = c.Id is null ? "" : ApprovalWorkflow.ChangedFields(("title", part.Title, c.Title.Trim()), ("instructions", part.Instructions, c.Instructions.NullIfBlank()),
            ("marks", part.MaximumMarks, c.MaximumMarks), ("questions to attempt", part.AttemptCount, c.AttemptCount));
        (part.Title, part.Instructions, part.MaximumMarks, part.AttemptCount) = (c.Title.Trim(), c.Instructions.NullIfBlank(), c.MaximumMarks, c.AttemptCount);
        part.SortOrder = c.SortOrder ?? part.SortOrder;
        await SaveStructureAsync(version, $"{(c.Id is null ? "Added" : "Edited")} {part.Title}{changes}", ct);
        return part.Id;
    }

    public async Task Handle(DeletePartCommand c, CancellationToken ct)
    {
        var version = await LoadDraftAsync(await db.PaperParts.Where(p => p.Id == c.Id).Select(p => p.PaperVersionId).FirstOrDefaultAsync(ct), ct);
        var part = version.Parts.First(p => p.Id == c.Id);
        await RemoveQuestionsAsync([.. part.Questions], ct);
        db.PaperParts.Remove(part);
        await SaveStructureAsync(version, $"Removed {part.Title}", ct);
    }

    public async Task<int> Handle(SaveQuestionCommand c, CancellationToken ct)
    {
        Question question;
        PaperVersion version;
        var changes = "";
        if (c.Id is null)
        {
            version = await LoadDraftAsync(await db.PaperParts.Where(p => p.Id == c.PartId).Select(p => p.PaperVersionId).FirstOrDefaultAsync(ct), ct);
            var part = version.Parts.First(p => p.Id == c.PartId);
            var parent = c.ParentId is null ? null : part.Questions.FirstOrDefault(q => q.Id == c.ParentId) ?? throw new NotFoundException("Parent question");
            if (parent is not null && Depth(parent) >= Question.MaximumDepth)
                throw new BusinessRuleException($"Questions can be nested {Question.MaximumDepth} levels deep at most.");
            // A question with subquestions is no longer answered itself.
            if (parent is { Children.Count: 0 }) await RemoveMarkingAsync([parent.Id], ct);

            var siblings = part.Questions.Where(q => q.ParentId == c.ParentId).ToList();
            var order = c.SortOrder ?? siblings.Select(q => q.SortOrder).DefaultIfEmpty().Max() + 1;
            var created = Enumerable.Range(0, c.Count).Select(i =>
            {
                var q = new Question { Part = part, Parent = parent, Number = Advance(c.Number.Trim(), i), Text = "", SortOrder = order + i };
                Apply(q);
                return q;
            }).ToList();
            foreach (var q in created) part.Questions.Add(q);
            question = created[0];
        }
        else
        {
            version = await LoadDraftAsync(await db.Questions.Where(q => q.Id == c.Id).Select(q => q.Part.PaperVersionId).FirstOrDefaultAsync(ct), ct);
            question = version.Parts.SelectMany(p => p.Questions).First(q => q.Id == c.Id);
            question.EnsureUnchanged(c.RowVersion);
            changes = ApprovalWorkflow.ChangedFields(("number", question.Number, c.Number.Trim()), ("text", question.Text, c.Text.Trim()), ("answer type", question.AnswerType, c.AnswerType),
                ("marks", question.MaximumMarks, c.MaximumMarks), ("compulsory", question.IsCompulsory, c.IsCompulsory),
                ("choice", question.ChoiceGroup, c.ChoiceGroup.NullIfBlank()), ("subquestions to attempt", question.AttemptCount, c.AttemptCount));
            question.Number = c.Number.Trim();
            question.SortOrder = c.SortOrder ?? question.SortOrder;
            Apply(question);
        }
        await SaveStructureAsync(version, c.Count > 1 && c.Id is null ? $"Added {c.Count} questions, starting at {PaperRules.FullNumber(question)}"
            : $"{(c.Id is null ? "Added" : "Edited")} question {PaperRules.FullNumber(question)}{changes}", ct);
        return question.Id;

        // Editing a question means someone has looked at it.
        void Apply(Question q) => (q.Text, q.AnswerType, q.MaximumMarks, q.IsCompulsory, q.ChoiceGroup, q.AttemptCount, q.ReviewReason) =
            (c.Text.Trim(), c.AnswerType, c.MaximumMarks, c.IsCompulsory, c.ChoiceGroup.NullIfBlank(), c.AttemptCount, null);
    }

    public async Task Handle(DeleteQuestionCommand c, CancellationToken ct)
    {
        var version = await LoadDraftAsync(await db.Questions.Where(q => q.Id == c.Id).Select(q => q.Part.PaperVersionId).FirstOrDefaultAsync(ct), ct);
        var question = version.Parts.SelectMany(p => p.Questions).First(q => q.Id == c.Id);
        var number = PaperRules.FullNumber(question);
        await RemoveQuestionsAsync([.. SelfAndDescendants(question)], ct);
        await SaveStructureAsync(version, $"Removed question {number}", ct);
    }

    private static int Depth(Question q) => q.Parent is null ? 1 : 1 + Depth(q.Parent);
    private static IEnumerable<Question> SelfAndDescendants(Question q) => q.Children.SelectMany(SelfAndDescendants).Prepend(q);
    private static string Advance(string number, int by) =>
        by == 0 ? number : int.TryParse(number, out var n) ? (n + by).ToString() : char.IsAsciiLetter((char)(number[0] + by)) ? ((char)(number[0] + by)).ToString()
            : throw new BusinessRuleException("There are not enough letters for that many questions. Use numbers instead.");

    private async Task RemoveQuestionsAsync(List<Question> questions, CancellationToken ct)
    {
        await RemoveMarkingAsync([.. questions.Select(q => q.Id)], ct);
        db.Questions.RemoveRange(questions);
    }

    /// <summary>A draft version copied from an approved one brings draft key and rubric items along; they go with their question.</summary>
    private async Task RemoveMarkingAsync(List<int> questionIds, CancellationToken ct)
    {
        foreach (var key in await db.AnswerKeys.Include(k => k.Items).Where(k => k.Items.Any(i => questionIds.Contains(i.QuestionId))).ToListAsync(ct))
            foreach (var item in key.Items.Where(i => questionIds.Contains(i.QuestionId)).ToList()) key.Items.Remove(item);
        foreach (var rubric in await db.MarkingRubrics.Include(r => r.Items).Where(r => r.Items.Any(i => questionIds.Contains(i.QuestionId))).ToListAsync(ct))
            foreach (var item in rubric.Items.Where(i => questionIds.Contains(i.QuestionId)).ToList()) rubric.Items.Remove(item);
    }

    private async Task<PaperVersion> LoadDraftAsync(int id, CancellationToken ct)
    {
        var version = await LoadAsync(id, ct);
        ApprovalWorkflow.EnsureDraft(version);
        return version;
    }

    private async Task<PaperVersion> LoadAsync(int id, CancellationToken ct)
    {
        var version = await db.PaperVersions.WithStructureAsync(id, ct) ?? throw new NotFoundException("Paper version, part or question");
        version.Paper.Examination.EnsureNotFinished();
        return version;
    }

    private Task SaveStructureAsync(PaperVersion version, string what, CancellationToken ct)
    {
        version.ContentUpdatedAt = clock.GetUtcNow().UtcDateTime;
        (version.StructureConfirmedAt, version.StructureConfirmedBy) = (null, null);
        workflow.Record(version, DocumentEventType.Edited, what);
        audit.AddFor(version, AuditActions.PaperStructureChanged, $"{what} in version {version.VersionNumber} of {version.Paper.Title}.");
        return db.SaveChangesAsync(ct);
    }
}

internal static class MarkingCopies
{
    public static AnswerKeyItem Copy(AnswerKeyItem i, Question question) => new()
    {
        Question = question, ModelAnswer = i.ModelAnswer, AcceptedAlternatives = [.. i.AcceptedAlternatives], KeyPoints = [.. i.KeyPoints],
        NumericalAnswer = i.NumericalAnswer, Unit = i.Unit, Solution = i.Solution, DiagramRequirements = i.DiagramRequirements, PartialMarks = i.PartialMarks
    };

    public static RubricItem Copy(RubricItem i, Question question) => new()
    {
        Question = question, PartialMarkingRules = i.PartialMarkingRules, ZeroMarkConditions = i.ZeroMarkConditions, AlternativeMethods = [.. i.AlternativeMethods], CommonMistakes = [.. i.CommonMistakes],
        NumericalTolerance = i.NumericalTolerance, ToleranceType = i.ToleranceType,
        Points = [.. i.Points.OrderBy(p => p.SortOrder).Select(p => new RubricPoint { SortOrder = p.SortOrder, Description = p.Description, Evidence = p.Evidence, Marks = p.Marks, AllowsPartial = p.AllowsPartial })]
    };
}
