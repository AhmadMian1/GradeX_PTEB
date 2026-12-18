using GradeX.Application.Features.Users;
using System.Globalization;
using System.Text.RegularExpressions;
using GradeX.Application.Common;
using GradeX.Domain.Academics;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.PaperUploads;

/// <summary>
/// The examination form checked against official records. Issues name what must be put right, per field; the other
/// members hold the matching records.
/// </summary>
public sealed class CheckedForm
{
    public Dictionary<PaperField, string> Issues { get; } = [];
    public string Name { get; set; } = "";
    public string Programme { get; set; } = "";
    public string Board { get; set; } = "";
    public string PaperType { get; set; } = "";
    public string? Instructions { get; set; }
    public DateOnly ExamDate { get; set; }
    public TimeOnly? StartTime { get; set; }
    public int DurationMinutes { get; set; }
    public decimal TotalMarks { get; set; }
    public List<string> Centres { get; set; } = [];
    public AcademicSession? Session { get; set; }
    public Technology? Technology { get; set; }
    public Subject? Subject { get; set; }
    /// <summary>The examination and paper these details already belong to, if any.</summary>
    public Examination? Examination { get; set; }
    public Paper? Paper { get; set; }
    public PaperVersion? Draft { get; set; }
}

/// <summary>Validates the form and matches it with sessions, technologies, subjects and existing examinations.</summary>
public sealed partial class PaperFormChecker(IApplicationDbContext db)
{
    public const string AllCentres = "All centres";
    public static bool IsOptional(PaperField field) => field is PaperField.StartTime or PaperField.Instructions;

    /// <param name="targetPaperId">The paper the file was uploaded for, when it was chosen beforehand.</param>
    public async Task<CheckedForm> CheckAsync(IReadOnlyDictionary<PaperField, string?> values, int? targetPaperId, CancellationToken ct)
    {
        var form = new CheckedForm();
        string? Get(PaperField field) => values.GetValueOrDefault(field).NullIfBlank();
        void Issue(PaperField field, string message) => form.Issues.TryAdd(field, message);

        foreach (var field in Enum.GetValues<PaperField>())
            if (Get(field) is null && !IsOptional(field)) Issue(field, "This was not found on the paper. Enter it.");

        string Text(PaperField field, int maximum)
        {
            var value = Get(field) ?? "";
            if (value.Length > maximum) Issue(field, $"Use at most {maximum} characters.");
            return value;
        }
        form.Name = Text(PaperField.ExaminationName, 200);
        form.Programme = Text(PaperField.Programme, 150);
        form.Board = Text(PaperField.Board, 150);
        form.Instructions = Text(PaperField.Instructions, 4000).NullIfBlank();
        form.PaperType = Text(PaperField.PaperType, 30).ToUpperInvariant();
        if (form.PaperType.Length > 0 && !TypePattern().IsMatch(form.PaperType)) Issue(PaperField.PaperType, "Enter A, B or another official paper type.");

        if (Get(PaperField.ExamDate) is { } date)
            if (DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)) form.ExamDate = day;
            else Issue(PaperField.ExamDate, "This is not a valid date.");
        if (Get(PaperField.StartTime) is { } time)
            if (TimeOnly.TryParseExact(time, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start)) form.StartTime = start;
            else Issue(PaperField.StartTime, "This is not a valid time.");
        if (Get(PaperField.Duration) is { } duration)
            if (int.TryParse(duration, out var minutes) && minutes is >= 10 and <= 600) form.DurationMinutes = minutes;
            else Issue(PaperField.Duration, "The duration must be between 10 and 600 minutes.");
        if (Get(PaperField.TotalMarks) is { } marks)
            if (decimal.TryParse(marks, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var total) && total is > 0 and <= 1000 && decimal.Round(total, 2) == total) form.TotalMarks = total;
            else Issue(PaperField.TotalMarks, "Enter marks between 0 and 1000.");
        if (Get(PaperField.Centres) is { } centres && !centres.Equals(AllCentres, StringComparison.OrdinalIgnoreCase))
        {
            form.Centres = [.. centres.Split(';').Clean().Distinct(StringComparer.OrdinalIgnoreCase)];
            if (form.Centres.Count is 0 or > 200 || form.Centres.Any(c => c.Length > 150)) Issue(PaperField.Centres, "List up to 200 centres of at most 150 characters, separated by semicolons.");
        }

        if (Get(PaperField.Session) is { } session)
        {
            form.Session = (await db.AcademicSessions.Where(s => s.IsActive).ToListAsync(ct)).FirstOrDefault(s => Same(s.Name, session));
            if (form.Session is null) Issue(PaperField.Session, "This session is not in the official records. Choose another or add it.");
        }
        if (Get(PaperField.Technology) is { } technology)
        {
            form.Technology = (await db.Technologies.Where(t => t.IsActive).ToListAsync(ct))
                .FirstOrDefault(t => Same(t.Code, technology) || Same(WithoutSuffix(t.Name), WithoutSuffix(technology)));
            if (form.Technology is null) Issue(PaperField.Technology, "This technology is not in the official records. Choose another or add it.");
        }
        if (Get(PaperField.SubjectCode) is { } code)
        {
            form.Subject = (await db.Subjects.Where(s => s.IsActive).Include(s => s.Technologies).ToListAsync(ct)).FirstOrDefault(s => Same(s.Code, code));
            if (form.Subject is null) Issue(PaperField.SubjectCode, "This subject code is not in the official records. Choose another or add it.");
            else
            {
                if (Get(PaperField.SubjectName) is { } name && !Same(name, form.Subject.Name)) Issue(PaperField.SubjectName, $"The official name of {form.Subject.Code} is {form.Subject.Name}.");
                if (form.Technology is not null && form.Subject.Technologies.All(t => t.TechnologyId != form.Technology.Id))
                    Issue(PaperField.Technology, $"{form.Subject.Code} is not a subject of {form.Technology.Name}. Check both, or add it to the technology.");
                if (form.TotalMarks > form.Subject.MaximumMarks) Issue(PaperField.TotalMarks, $"{form.Subject.Code} carries only {form.Subject.MaximumMarks:0.##} marks.");
            }
        }

        if (form.Session is not null && form.Name.Length > 0) await MatchExistingAsync(form, targetPaperId, Issue, ct);
        return form;
    }

    private async Task MatchExistingAsync(CheckedForm form, int? targetPaperId, Action<PaperField, string> issue, CancellationToken ct)
    {
        var target = targetPaperId is null ? null : await db.Papers.Include(p => p.Examination).ThenInclude(e => e.AcademicSession).Include(p => p.Subject).FirstAsync(p => p.Id == targetPaperId, ct);
        form.Examination = target?.Examination ?? await db.Examinations.Where(e => e.Name == form.Name && e.AcademicSessionId == form.Session!.Id
            && (e.Programme == null || e.Programme == form.Programme) && e.Status != ExaminationStatus.Cancelled).OrderByDescending(e => e.Id).FirstOrDefaultAsync(ct);
        if (form.Examination is not { } examination) return;

        if (!examination.IsPlanning) issue(PaperField.ExaminationName, $"{examination.Code} has already started, so no paper can be added to it.");
        if (target is not null)
        {
            if (!Same(examination.Name, form.Name)) issue(PaperField.ExaminationName, $"This file was uploaded for {examination.Name}.");
            if (examination.AcademicSessionId != form.Session!.Id) issue(PaperField.Session, $"This file was uploaded for an examination in {examination.AcademicSession.Name}.");
            if (form.Subject is not null && form.Subject.Id != target.SubjectId) issue(PaperField.SubjectCode, $"This file was uploaded for {target.Subject.Code}.");
            if (form.PaperType.Length > 0 && !Same(form.PaperType, target.PaperType)) issue(PaperField.PaperType, $"This file was uploaded for paper {target.PaperType}.");
        }
        if (examination.Programme is not null && form.Programme.Length > 0 && !Same(examination.Programme, form.Programme)) issue(PaperField.Programme, $"{examination.Code} is for {examination.Programme}.");
        if (examination.Board is not null && form.Board.Length > 0 && !Same(examination.Board, form.Board)) issue(PaperField.Board, $"{examination.Code} is conducted by {examination.Board}.");
        if (examination.Board is not null && !form.Centres.Order().SequenceEqual(examination.Centres.Order(), StringComparer.OrdinalIgnoreCase))
            issue(PaperField.Centres, $"{examination.Code} covers {DescribeCentres(examination.Centres)}. Change that on the examination, or enter the same here.");

        if (form.Subject is null) return;
        form.Paper = await db.Papers.Include(p => p.Versions).FirstOrDefaultAsync(p => p.ExaminationId == examination.Id && p.SubjectId == form.Subject.Id && p.PaperType == form.PaperType, ct);
        var latest = form.Paper?.Versions.MaxBy(v => v.VersionNumber);
        if (latest?.Status == DocumentStatus.Draft) form.Draft = latest;
        else if (latest is not null)
            issue(PaperField.PaperType, latest.Status == DocumentStatus.Submitted ? "This paper is waiting for approval. Withdraw it before replacing the original."
                : "This paper is already approved. Start a new version of it, then upload the changed original.");
    }

    public static string DescribeCentres(List<string> centres) => centres.Count == 0 ? AllCentres : string.Join("; ", centres);

    /// <summary>Compares letters and digits only, so "MATH 113" equals "MATH-113".</summary>
    internal static bool Same(string a, string b) => string.Equals(Plain(a), Plain(b), StringComparison.OrdinalIgnoreCase);
    private static string Plain(string text) => string.Concat(text.Where(char.IsLetterOrDigit));
    private static string WithoutSuffix(string technology) => SuffixPattern().Replace(technology.Trim(), "");

    [GeneratedRegex(@"\s+(technology|trade)$", RegexOptions.IgnoreCase)] private static partial Regex SuffixPattern();
    [GeneratedRegex(@"^[A-Z0-9][A-Z0-9 ./_-]{0,29}$")] private static partial Regex TypePattern();
}
