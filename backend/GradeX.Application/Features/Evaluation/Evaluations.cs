using FluentValidation;
using GradeX.Application.Common;
using GradeX.Domain.Academics;
using GradeX.Domain.Evaluation;
using GradeX.Domain.Identity;
using GradeX.Domain.Scanning;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Evaluation;

/// <summary>Where a handed-over book stands between the AI and the examiner.</summary>
public enum EvaluationStage { NotEvaluated, Queued, Running, Failed, Evaluated, Marking, Submitted }

/// <summary>RollNumber and Candidate are filled only for users who may see candidates.</summary>
public sealed record EvaluationListItemDto(int AnswerBookId, string Code, string? RollNumber, string? Candidate, string ExaminationCode, string SubjectCode, string SubjectName, string PaperType,
    EvaluationStage Stage, string? Error, int NeedsReview, string? Examiner, int Marked, int Questions, decimal? TotalMarks, decimal MaximumMarks, DateTime? CompletedAt);
/// <summary>Configured: the server has an API key. Waiting: handed-over books never evaluated.</summary>
public sealed record EvaluationServiceDto(bool Configured, bool Automatic, int Waiting, int Queued, int Running, int Failed, int Evaluated, int Marking, int Submitted);

/// <summary>One question in the report: what the student wrote, what was recommended and what the examiner decided.</summary>
public sealed record ReportQuestionDto(int Id, string Number, string Text, decimal MaximumMarks, RecommendationDto? Recommendation, ExaminerMarkDto? Mark);
public sealed record ReportPartDto(string Title, string AttemptRule, decimal MaximumMarks, decimal? Marks, IReadOnlyList<ReportQuestionDto> Questions);
/// <summary>
/// The evaluation of one student's answer book. TotalMarks is set once the examiner has submitted; until then only the AI
/// total is known. The result stays provisional until moderation and publication. Passed is null while there is no total,
/// or when the subject has marks outside this paper.
/// </summary>
public sealed record EvaluationReportDto(int AnswerBookId, string Code, string? BarcodeSerial, string? RollNumber, string? Candidate, string? RegistrationNumber, string? Technology,
    string ExaminationCode, string ExaminationName, string SubjectCode, string SubjectName, string PaperType, DateOnly? ExamDate, int PageCount, int WrittenPages, int BlankPages,
    EvaluationStage Stage, string? Error, string? Engine, DateTime? EvaluatedAt, IReadOnlyList<int> PagesSent, IReadOnlyList<int> PagesWithheld, decimal? RecommendedTotal,
    decimal? TotalMarks, decimal MaximumMarks, decimal? PassingMarks, bool? Passed, string? Examiner, DateTime? SubmittedAt, string? Comment,
    IReadOnlyList<ReportPartDto> Parts, IReadOnlyList<UnmatchedDto> Unmatched);

public sealed record GetEvaluationsQuery(string? Search = null, int? ExaminationId = null, int? PaperId = null, EvaluationStage? Stage = null, int Page = 1, int PageSize = 10)
    : IRequest<PagedResult<EvaluationListItemDto>>, IPagedQuery;
public sealed record GetEvaluationServiceQuery : IRequest<EvaluationServiceDto>;
public sealed record GetEvaluationReportQuery(int AnswerBookId) : IRequest<EvaluationReportDto>;

internal sealed class GetEvaluationsValidator : AbstractValidator<GetEvaluationsQuery>
{
    public GetEvaluationsValidator() { this.AddPagingRules(); RuleFor(q => q.Search).MaximumLength(100); RuleFor(q => q.Stage).IsInEnum(); }
}

internal sealed class EvaluationQueries(IApplicationDbContext db, MarkingRules rules, IAnswerEvaluator evaluator, ICurrentUser currentUser) :
    IRequestHandler<GetEvaluationsQuery, PagedResult<EvaluationListItemDto>>, IRequestHandler<GetEvaluationServiceQuery, EvaluationServiceDto>,
    IRequestHandler<GetEvaluationReportQuery, EvaluationReportDto>
{
    private bool SeesCandidates => currentUser.Permissions.Contains(Permissions.CandidatesView);

    private static EvaluationStage Stage(MarkSheetStatus? sheet, EvaluationStatus? run) => (sheet, run) switch
    {
        (MarkSheetStatus.Submitted, _) => EvaluationStage.Submitted,
        (MarkSheetStatus.InProgress, _) => EvaluationStage.Marking,
        (_, null) => EvaluationStage.NotEvaluated,
        (_, EvaluationStatus.Queued) => EvaluationStage.Queued,
        (_, EvaluationStatus.Running) => EvaluationStage.Running,
        (_, EvaluationStatus.Failed) => EvaluationStage.Failed,
        _ => EvaluationStage.Evaluated
    };

    public async Task<PagedResult<EvaluationListItemDto>> Handle(GetEvaluationsQuery q, CancellationToken ct)
    {
        var sees = SeesCandidates;
        var books = db.AnswerBooks.AsNoTracking().Where(b => b.Status == AnswerBookStatus.ReadyForEvaluation);
        if (q.ExaminationId is { } examinationId) books = books.Where(b => b.ExaminationId == examinationId);
        if (q.PaperId is { } paperId) books = books.Where(b => b.PaperId == paperId);
        if (q.Search?.Trim() is { Length: > 0 } search)
            books = books.Where(b => b.Code.Contains(search) || b.Paper.Subject.Code.Contains(search) || b.Paper.Subject.Name.Contains(search)
                || sees && (b.RollNumber!.Contains(search) || b.Candidate!.FullName.Contains(search)));
        var rows = books.Select(b => new
        {
            Book = b, Run = db.EvaluationRuns.Where(r => r.AnswerBookId == b.Id).OrderByDescending(r => r.Id).FirstOrDefault(), Sheet = db.MarkSheets.FirstOrDefault(s => s.AnswerBookId == b.Id)
        });
        rows = q.Stage switch
        {
            null => rows,
            EvaluationStage.Submitted => rows.Where(x => x.Sheet!.Status == MarkSheetStatus.Submitted),
            EvaluationStage.Marking => rows.Where(x => x.Sheet!.Status == MarkSheetStatus.InProgress),
            EvaluationStage.NotEvaluated => rows.Where(x => x.Sheet == null && x.Run == null),
            EvaluationStage.Queued => rows.Where(x => x.Sheet == null && x.Run!.Status == EvaluationStatus.Queued),
            EvaluationStage.Running => rows.Where(x => x.Sheet == null && x.Run!.Status == EvaluationStatus.Running),
            EvaluationStage.Failed => rows.Where(x => x.Sheet == null && x.Run!.Status == EvaluationStatus.Failed),
            _ => rows.Where(x => x.Sheet == null && x.Run!.Status == EvaluationStatus.Completed)
        };
        var page = await rows.OrderByDescending(x => x.Book.ReadyAt).ThenByDescending(x => x.Book.Id).Select(x => new
        {
            x.Book.Id, x.Book.Code, x.Book.RollNumber, Name = x.Book.Candidate!.FullName, Examination = x.Book.Batch.Examination.Code, Subject = x.Book.Paper.Subject.Code,
            SubjectName = x.Book.Paper.Subject.Name, x.Book.Paper.PaperType, Run = (EvaluationStatus?)x.Run!.Status, x.Run.Error,
            Review = db.MarkRecommendations.Count(r => r.RunId == x.Run.Id && r.NeedsReview), Sheet = (MarkSheetStatus?)x.Sheet!.Status, Marker = x.Sheet.Examiner.FullName,
            Allocated = db.AnswerBookAllocations.Where(a => a.RegistrationSubjectId == x.Book.RegistrationSubjectId && a.PaperId == x.Book.PaperId).Select(a => a.Assignment.Examiner.FullName).FirstOrDefault(),
            Marked = (int?)x.Sheet.Marks.Count ?? 0, Questions = db.Questions.Count(question => question.Part.PaperVersionId == x.Book.PaperVersionId && !question.Children.Any()),
            x.Sheet.TotalMarks, Maximum = x.Book.PaperVersion!.TotalMarks, x.Run.CompletedAt
        }).ToPagedResultAsync(q, ct);
        return new PagedResult<EvaluationListItemDto>([.. page.Items.Select(x => new EvaluationListItemDto(x.Id, x.Code, sees ? x.RollNumber : null, sees ? x.Name : null, x.Examination, x.Subject,
            x.SubjectName, x.PaperType, Stage(x.Sheet, x.Run), x.Run == EvaluationStatus.Failed ? x.Error : null, x.Review, x.Marker ?? x.Allocated, x.Marked, x.Questions, x.TotalMarks, x.Maximum,
            x.CompletedAt))], page.Page, page.PageSize, page.TotalCount);
    }

    public async Task<EvaluationServiceDto> Handle(GetEvaluationServiceQuery q, CancellationToken ct)
    {
        var states = await db.AnswerBooks.AsNoTracking().Where(b => b.Status == AnswerBookStatus.ReadyForEvaluation).Select(b => new
        {
            Run = db.EvaluationRuns.Where(r => r.AnswerBookId == b.Id).OrderByDescending(r => r.Id).Select(r => (EvaluationStatus?)r.Status).FirstOrDefault(),
            Sheet = db.MarkSheets.Where(s => s.AnswerBookId == b.Id).Select(s => (MarkSheetStatus?)s.Status).FirstOrDefault()
        }).GroupBy(x => new { x.Run, x.Sheet }).Select(g => new { g.Key.Run, g.Key.Sheet, Count = g.Count() }).ToListAsync(ct);
        int Count(EvaluationStage stage) => states.Where(s => Stage(s.Sheet, s.Run) == stage).Sum(s => s.Count);
        return new EvaluationServiceDto(evaluator.IsConfigured, evaluator.IsAutomatic, Count(EvaluationStage.NotEvaluated), Count(EvaluationStage.Queued), Count(EvaluationStage.Running),
            Count(EvaluationStage.Failed), Count(EvaluationStage.Evaluated), Count(EvaluationStage.Marking), Count(EvaluationStage.Submitted));
    }

    public async Task<EvaluationReportDto> Handle(GetEvaluationReportQuery q, CancellationToken ct)
    {
        var book = await db.AnswerBooks.AsNoTracking().Include(b => b.Paper).ThenInclude(p => p.Subject).Include(b => b.Paper.Examination).Include(b => b.Candidate)
            .Include(b => b.Registration).ThenInclude(r => r!.Technology).Include(b => b.RegistrationSubject).ThenInclude(s => s!.ExaminationSubject)
            .FirstOrDefaultAsync(b => b.Id == q.AnswerBookId && b.Status == AnswerBookStatus.ReadyForEvaluation, ct) ?? throw new NotFoundException("The evaluation of this answer book");
        var run = await rules.LatestRunAsync(book.Id, ct);
        var sheet = await db.MarkSheets.AsNoTracking().Include(s => s.Marks).Include(s => s.Examiner).FirstOrDefaultAsync(s => s.AnswerBookId == book.Id, ct);
        var version = await rules.PaperVersionAsync(book.PaperVersionId!.Value, ct);
        var recommendations = run?.Status == EvaluationStatus.Completed ? run.Recommendations.ToDictionary(r => r.QuestionId) : [];
        var marks = sheet?.Marks.ToDictionary(m => m.QuestionId) ?? [];
        var submitted = sheet?.Status == MarkSheetStatus.Submitted;
        var parts = version.Parts.OrderBy(p => p.SortOrder).Select(part =>
        {
            var questions = PaperRules.Leaves(version).Where(x => x.PartId == part.Id).ToList();
            return new ReportPartDto(part.Title, PaperRules.DescribeRule(part.AttemptCount, [.. PaperRules.Roots(part)]), part.MaximumMarks,
                submitted ? questions.Select(x => marks[x.Id]).Where(m => m.Counts == true).Sum(m => m.Marks) : null,
                [.. questions.Select(x => new ReportQuestionDto(x.Id, PaperRules.FullNumber(x), x.Text, x.MaximumMarks,
                    recommendations.TryGetValue(x.Id, out var r) ? MarkingRules.ToDto(r) : null, marks.TryGetValue(x.Id, out var m) ? MarkingRules.ToDto(m) : null))]);
        }).ToList();
        // Pass or fail can be told from this paper alone only when it carries all the marks of the subject.
        var subject = book.RegistrationSubject!.ExaminationSubject;
        var whole = subject.MaximumMarks == version.TotalMarks;
        var sees = SeesCandidates;
        return new EvaluationReportDto(book.Id, book.Code, sees ? book.BarcodeSerial : null, sees ? book.RollNumber : null, sees ? book.Candidate!.FullName : null,
            sees ? book.Candidate!.RegistrationNumber : null, sees ? book.Registration!.Technology.Name : null, book.Paper.Examination.Code, book.Paper.Examination.Name, book.Paper.Subject.Code,
            book.Paper.Subject.Name, book.Paper.PaperType, book.Paper.ExamDate, book.PageCount, book.WrittenPages, book.BlankPages, Stage(sheet?.Status, run?.Status),
            run?.Status == EvaluationStatus.Failed ? run.Error : null, run?.Engine, run?.CompletedAt, run?.PagesSent ?? [], run?.PagesWithheld ?? [],
            recommendations.Count > 0 ? PaperRules.Total(version, recommendations.ToDictionary(x => x.Key, x => x.Value.RecommendedMarks)).Total : null,
            submitted ? sheet!.TotalMarks : null, version.TotalMarks, whole ? subject.PassingMarks : null, submitted && whole ? sheet!.TotalMarks >= subject.PassingMarks : null,
            sheet?.Examiner.FullName, sheet?.SubmittedAt, sheet?.Comment, parts, MarkingRules.Unmatched(run));
    }
}
