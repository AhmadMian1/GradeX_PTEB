using System.Text.Json;
using GradeX.Application.Common;
using GradeX.Domain.Academics;
using GradeX.Domain.Evaluation;
using GradeX.Domain.Results;
using GradeX.Domain.Scanning;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Results;

/// <summary>
/// Builds candidate results from the marks a Super Admin approved (MarkSheets with Status Submitted), and checks them.
/// Approved marks are read, never changed. Nothing is passed, failed or graded here: that waits for the official PBTE rules.
/// </summary>
public sealed class ResultCompiler(IApplicationDbContext db, TimeProvider clock)
{
    private sealed record BookRow(int Id, string Code, int RegistrationSubjectId, int ExaminationId, int SubjectId, AnswerBookStatus Status);
    private sealed record SheetRow(int Id, int AnswerBookId, decimal TotalMarks, decimal MaximumMarks, DateTime SubmittedAt, int? DecidedBy);

    /// <summary>The registrations a batch covers: registered, in the examination, of its technology if it has one.</summary>
    public IQueryable<ExamRegistration> InScope(int examinationId, int? technologyId) => db.ExamRegistrations.Where(r =>
        r.ExaminationId == examinationId && r.Status == RegistrationStatus.Registered && (technologyId == null || r.TechnologyId == technologyId));

    /// <summary>Candidate results for the given registrations, not yet saved. Each subject points at its approved source.</summary>
    public async Task<List<CandidateResult>> BuildAsync(int examinationId, IQueryable<ExamRegistration> registrations, CancellationToken ct)
    {
        var regs = await registrations.AsNoTracking().Include(r => r.Subjects).ThenInclude(s => s.ExaminationSubject).ToListAsync(ct);
        var subjectIds = regs.SelectMany(r => r.Subjects).Select(s => s.Id).ToHashSet();
        var books = (await db.AnswerBooks.AsNoTracking()
            .Where(b => b.RegistrationSubjectId != null && b.Registration!.ExaminationId == examinationId && b.Status != AnswerBookStatus.Rejected)
            .Select(b => new BookRow(b.Id, b.Code, b.RegistrationSubjectId!.Value, b.ExaminationId, b.Paper.SubjectId, b.Status)).ToListAsync(ct))
            .Where(b => subjectIds.Contains(b.RegistrationSubjectId)).ToList();
        var bookIds = books.Select(b => b.Id).ToHashSet();
        var sheets = (await db.MarkSheets.AsNoTracking()
            .Where(s => s.Status == MarkSheetStatus.Submitted && s.AnswerBook.Registration!.ExaminationId == examinationId)
            .Select(s => new SheetRow(s.Id, s.AnswerBookId, s.TotalMarks!.Value, s.MaximumMarks, s.SubmittedAt!.Value, s.DecidedBy)).ToListAsync(ct))
            .Where(s => bookIds.Contains(s.AnswerBookId)).ToDictionary(s => s.AnswerBookId);
        var booksBySubject = books.ToLookup(b => b.RegistrationSubjectId);
        var now = clock.GetUtcNow().UtcDateTime;

        return [.. regs.Select(reg =>
        {
            var subjects = reg.Subjects.OrderBy(s => s.ExaminationSubjectId).Select(s => Subject(s, booksBySubject[s.Id].ToList(), sheets)).ToList();
            var result = new CandidateResult { RegistrationId = reg.Id, MaximumMarks = subjects.Sum(s => s.MaximumMarks), CompiledAt = now, Subjects = subjects };
            Totals(result);
            return result;
        })];
    }

    private static CandidateSubjectResult Subject(RegistrationSubject rs, List<BookRow> books, Dictionary<int, SheetRow> sheets)
    {
        var es = rs.ExaminationSubject;
        var row = new CandidateSubjectResult { RegistrationSubjectId = rs.Id, ExaminationSubjectId = es.Id, MaximumMarks = es.MaximumMarks };
        var approved = books.Where(b => sheets.ContainsKey(b.Id)).ToList();
        if (approved.Count > 1)
        {
            (row.Status, row.Note) = (SubjectResultStatus.Duplicate, $"{approved.Count} answer books have approved marks: {string.Join(", ", approved.Select(b => b.Code))}.");
            return row;
        }
        if (approved.Count == 0)
        {
            var open = books.FirstOrDefault();
            (row.Status, row.AnswerBookId, row.Note) = open is null
                ? (SubjectResultStatus.Missing, (int?)null, "No answer book of this subject has been scanned for the candidate.")
                : (SubjectResultStatus.Pending, open.Id, $"Answer book {open.Code} has no approved marks yet.");
            return row;
        }

        var book = approved[0];
        var sheet = sheets[book.Id];
        (row.MarkSheetId, row.AnswerBookId, row.ObtainedMarks, row.PaperMaximumMarks, row.ApprovedAt, row.ApprovedBy) =
            (sheet.Id, book.Id, sheet.TotalMarks, sheet.MaximumMarks, sheet.SubmittedAt, sheet.DecidedBy);
        (row.Status, row.Note) =
            book.SubjectId != es.SubjectId || book.ExaminationId != es.ExaminationId ? (SubjectResultStatus.Invalid, $"Answer book {book.Code} belongs to another subject or examination.")
            : sheet.MaximumMarks > es.MaximumMarks ? (SubjectResultStatus.Invalid, $"The paper is worth {sheet.MaximumMarks:0.##}, more than the subject's {es.MaximumMarks:0.##}.")
            : sheet.MaximumMarks < es.MaximumMarks ? (SubjectResultStatus.Incomplete, $"The written paper is worth {sheet.MaximumMarks:0.##} of the subject's {es.MaximumMarks:0.##}; the other {es.MaximumMarks - sheet.MaximumMarks:0.##} marks (practical or sessional) are not in GradeX yet.")
            : (SubjectResultStatus.Approved, null);
        return row;
    }

    /// <summary>Total and percentage, only when every subject is approved for its full maximum.</summary>
    public static void Totals(CandidateResult result)
    {
        var subjects = result.Subjects;
        var complete = subjects.Count > 0 && subjects.All(s => s.Status == SubjectResultStatus.Approved);
        result.Status = complete ? CandidateResultStatus.Complete
            : subjects.Count == 0 || subjects.Any(s => s.Status is SubjectResultStatus.Duplicate or SubjectResultStatus.Invalid or SubjectResultStatus.Incomplete)
                ? CandidateResultStatus.Exception : CandidateResultStatus.Pending;
        result.ObtainedMarks = complete ? subjects.Sum(s => s.ObtainedMarks!.Value) : null;
        result.Percentage = complete ? Percentage(result.ObtainedMarks!.Value, result.MaximumMarks) : null;
    }

    public static decimal? Percentage(decimal obtained, decimal maximum) =>
        maximum <= 0 ? null : Math.Round(obtained / maximum * 100, 4, MidpointRounding.AwayFromZero);

    public sealed record CheckDto(string Key, string Label, int Records, int Failed);

    /// <summary>Runs every check over the batch as it stands and records what was found. Nothing is corrected here.</summary>
    public async Task<ResultValidationRun> ValidateAsync(ResultBatch batch, int userId, CancellationToken ct)
    {
        var results = await db.CandidateResults.AsNoTracking().Where(r => r.BatchId == batch.Id)
            .Include(r => r.Subjects).ThenInclude(s => s.ExaminationSubject).ThenInclude(es => es.Subject)
            .Include(r => r.Registration).ThenInclude(r => r.Subjects).ToListAsync(ct);
        var sheetIds = results.SelectMany(r => r.Subjects).Where(s => s.MarkSheetId != null).Select(s => s.MarkSheetId!.Value).ToHashSet();
        var sheets = await db.MarkSheets.AsNoTracking().Where(s => sheetIds.Contains(s.Id)).Select(s => new { s.Id, s.Status, s.TotalMarks, s.MaximumMarks }).ToDictionaryAsync(s => s.Id, ct);
        var regIds = results.Select(r => r.RegistrationId).ToHashSet();
        var elsewhere = (await db.CandidateResults.AsNoTracking()
            .Where(r => r.BatchId != batch.Id && r.Batch.ExaminationId == batch.ExaminationId && r.Batch.Status != ResultBatchStatus.Discarded)
            .Select(r => new { r.RegistrationId, r.Batch.Number }).ToListAsync(ct)).Where(r => regIds.Contains(r.RegistrationId)).ToLookup(r => r.RegistrationId, r => r.Number);

        var run = new ResultValidationRun { BatchId = batch.Id, RunAt = clock.GetUtcNow().UtcDateTime, RunBy = userId };
        var checks = new List<CheckDto>();
        void Check(string key, string label, int records, IEnumerable<ResultValidationException> found)
        {
            var list = found.Select(x => { x.Check = key; return x; }).ToList();
            foreach (var x in list) run.Exceptions.Add(x);
            checks.Add(new CheckDto(key, label, records, list.Count));
        }
        ResultValidationException For(CandidateResult r, ResultExceptionCategory category, string message, CandidateSubjectResult? s = null) => new()
        {
            CandidateResultId = r.Id, SubjectResultId = s?.Id, RollNumber = r.Registration.RollNumber, SubjectCode = s?.ExaminationSubject.Subject.Code,
            Category = category, Message = message.Length > 500 ? message[..500] : message
        };
        var subjectRows = results.SelectMany(r => r.Subjects.Select(s => (r, s))).ToList();

        Check("candidates", "Candidate matching", results.Count, results.Where(r =>
                r.Registration.Status != RegistrationStatus.Registered || r.Registration.ExaminationId != batch.ExaminationId
                || batch.TechnologyId != null && r.Registration.TechnologyId != batch.TechnologyId)
            .Select(r => For(r, ResultExceptionCategory.InvalidRegistration, "The registration is cancelled or does not belong to this examination or technology. Recompile.")));
        Check("duplicates", "Duplicate results", results.Count, results.Where(r => elsewhere[r.RegistrationId].Any())
            .Select(r => For(r, ResultExceptionCategory.DuplicateResult, $"This candidate also has a result in batch {string.Join(", ", elsewhere[r.RegistrationId])}. Discard one of the batches.")));
        Check("registeredSubjects", "Registered subjects", results.Count, results.Where(r =>
                r.Subjects.Count == 0 || !r.Subjects.Select(s => s.RegistrationSubjectId).Order().SequenceEqual(r.Registration.Subjects.Select(s => s.Id).Order()))
            .Select(r => For(r, ResultExceptionCategory.IncompleteRegistration, r.Subjects.Count == 0
                ? "The candidate has no registered subjects." : "The candidate's registered subjects changed after compilation. Recompile.")));
        Check("subjectMarks", "Subject marks", subjectRows.Count, subjectRows.Where(x => x.s.Status != SubjectResultStatus.Approved).Select(x => For(x.r, x.s.Status switch
        {
            SubjectResultStatus.Missing => ResultExceptionCategory.MissingSubjectMarks,
            SubjectResultStatus.Pending => ResultExceptionCategory.PendingEvaluation,
            SubjectResultStatus.Duplicate => ResultExceptionCategory.DuplicateResult,
            SubjectResultStatus.Incomplete => ResultExceptionCategory.MissingComponent,
            _ => ResultExceptionCategory.IncorrectMaximumMarks
        }, x.s.Note ?? "The subject has no approved marks.", x.s)));
        Check("approvals", "Approval records", sheetIds.Count, subjectRows.Where(x => x.s.MarkSheetId != null).SelectMany(x =>
        {
            var sheet = sheets.GetValueOrDefault(x.s.MarkSheetId!.Value);
            return sheet is null || sheet.Status != MarkSheetStatus.Submitted
                ? [For(x.r, ResultExceptionCategory.UnapprovedSubjectResult, "The marks this result was compiled from are no longer approved.", x.s)]
                : sheet.TotalMarks != x.s.ObtainedMarks || sheet.MaximumMarks != x.s.PaperMaximumMarks
                    ? [For(x.r, ResultExceptionCategory.CalculationMismatch, "The compiled marks differ from the approved marks. Recompile.", x.s)]
                    : x.s.ExaminationSubject.MaximumMarks != x.s.MaximumMarks
                        ? [For(x.r, ResultExceptionCategory.IncorrectMaximumMarks, "The subject's maximum changed after compilation. Recompile.", x.s)]
                        : Array.Empty<ResultValidationException>();
        }));
        Check("marks", "Marks within limits", subjectRows.Count, subjectRows.Where(x => x.s.ObtainedMarks is { } m && (m < 0 || m > (x.s.PaperMaximumMarks ?? x.s.MaximumMarks)))
            .Select(x => For(x.r, ResultExceptionCategory.MarksExceedMaximum, $"{x.s.ObtainedMarks:0.##} marks are outside 0 to {x.s.PaperMaximumMarks ?? x.s.MaximumMarks:0.##}.", x.s)));
        Check("totals", "Totals and percentage", results.Count, results.Where(r =>
        {
            var max = r.Subjects.Sum(s => s.MaximumMarks);
            var complete = r.Subjects.Count > 0 && r.Subjects.All(s => s.Status == SubjectResultStatus.Approved);
            var obtained = complete ? r.Subjects.Sum(s => s.ObtainedMarks!.Value) : (decimal?)null;
            return r.MaximumMarks != max || r.ObtainedMarks != obtained || r.Percentage != (obtained is { } o ? Percentage(o, max) : null)
                || (r.Status == CandidateResultStatus.Complete) != complete;
        }).Select(r => For(r, ResultExceptionCategory.CalculationMismatch, "The total or percentage does not match the subject marks. Recompile.")));

        run.Passed = run.Exceptions.Count == 0;
        run.Checks = JsonSerializer.Serialize(checks, JsonSerializerOptions.Web);
        db.ResultValidationRuns.Add(run);
        (batch.ValidationPassed, batch.ValidatedAt) = (run.Passed, run.RunAt);
        return run;
    }

    public static List<CheckDto> ChecksOf(ResultValidationRun? run) =>
        run is null ? [] : JsonSerializer.Deserialize<List<CheckDto>>(run.Checks, JsonSerializerOptions.Web)!;
}
