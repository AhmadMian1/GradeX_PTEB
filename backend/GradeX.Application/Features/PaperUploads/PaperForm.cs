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
    /// <summary>What saving will add to the official records, per field. Notes do not stop the save.</summary>
    public Dictionary<PaperField, string> Notes { get; } = [];
    /// <summary>The subject is added to the subjects of the technology when the examination is saved.</summary>
    public bool LinksSubjectToTechnology { get; set; }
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
    public static bool IsOptional(PaperField field) => field is PaperField.StartTime or PaperField.Instructions or PaperField.PassingMarks;
    /// <summary>Typed by a person from the paper, never read by GradeX (user decision, 2026-12-30). A value that is not in the
    /// official records yet is added to them when the examination is saved.</summary>
    public static bool EnteredByPerson(PaperField field) => field is PaperField.Session or PaperField.Technology or PaperField.SubjectCode;
    /// <summary>Records added from a paper are new when their Id is still 0.</summary>
    public static bool IsNew(Domain.Common.AuditableEntity? record) => record is { Id: 0 };

    /// <param name="targetPaperId">The paper the file was uploaded for, when it was chosen beforehand.</param>
    public async Task<CheckedForm> CheckAsync(IReadOnlyDictionary<PaperField, string?> values, int? targetPaperId, CancellationToken ct)
    {
        var form = new CheckedForm();
        string? Get(PaperField field) => values.GetValueOrDefault(field).NullIfBlank();
        void Issue(PaperField field, string message) => form.Issues.TryAdd(field, message);

        foreach (var field in Enum.GetValues<PaperField>())
            if (Get(field) is null && !IsOptional(field)) Issue(field, EnteredByPerson(field) ? "Enter this from the paper." : "This was not found on the paper. Enter it.");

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
            var years = SessionName(session);
            form.Session = (await db.AcademicSessions.ToListAsync(ct)).FirstOrDefault(s => Same(s.Name, session) || years is not null && Same(s.Name, years));
            if (form.Session is { IsActive: false }) Issue(PaperField.Session, $"The session {form.Session.Name} is closed in the official records. Reopen it there, or enter another.");
            else if (form.Session is null && years is null) Issue(PaperField.Session, "Enter the session as two years, for example 2026-2027.");
            else if (form.Session is null)
            {
                int first = int.Parse(years![..4], CultureInfo.InvariantCulture), second = first + 1;
                // The paper does not print the session's dates: the new record spans both years, to be narrowed under Sessions.
                form.Session = new AcademicSession { Name = years, StartDate = new DateOnly(first, 1, 1), EndDate = new DateOnly(second, 12, 31) };
                form.Notes[PaperField.Session] = $"New session: {years} is added to the official records when you save, dated 1 January {first} to 31 December {second}. Change the dates under Sessions if they differ.";
            }
        }
        if (Get(PaperField.Technology) is { } technology)
        {
            var technologies = await db.Technologies.ToListAsync(ct);
            form.Technology = technologies.FirstOrDefault(t => Same(t.Code, technology) || Same(WithoutSuffix(t.Name), WithoutSuffix(technology)));
            if (form.Technology is { IsActive: false }) Issue(PaperField.Technology, $"{form.Technology.Name} is closed in the official records. Reopen it there, or enter another.");
            else if (form.Technology is null && (technology.Length > 150 || !technology.Any(char.IsLetter))) Issue(PaperField.Technology, "Enter the technology or trade as printed, in at most 150 characters.");
            else if (form.Technology is null)
            {
                form.Technology = new Technology { Code = TechnologyCode(technology, technologies.Select(t => t.Code)), Name = technology };
                form.Notes[PaperField.Technology] = $"New technology: {technology} (code {form.Technology.Code}) is added to the official records when you save.";
            }
        }
        if (Get(PaperField.SubjectCode) is { } code)
        {
            form.Subject = (await db.Subjects.Include(s => s.Technologies).ToListAsync(ct)).FirstOrDefault(s => Same(s.Code, code));
            if (form.Subject is { IsActive: false }) Issue(PaperField.SubjectCode, $"{form.Subject.Code} is closed in the official records. Reopen it there, or enter another.");
            else if (form.Subject is null) NewSubject(form, code.Trim().ToUpperInvariant(), Get(PaperField.SubjectName), Get(PaperField.PassingMarks), Issue);
            else
            {
                if (Get(PaperField.SubjectName) is { } name && !Same(name, form.Subject.Name)) Issue(PaperField.SubjectName, $"The official name of {form.Subject.Code} is {form.Subject.Name}.");
                if (form.TotalMarks > form.Subject.MaximumMarks) Issue(PaperField.TotalMarks, $"{form.Subject.Code} carries only {form.Subject.MaximumMarks:0.##} marks.");
            }
            if (form.Subject is not null && form.Technology is not null && !form.Issues.ContainsKey(PaperField.SubjectCode)
                && (IsNew(form.Technology) || form.Subject.Technologies.All(t => t.TechnologyId != form.Technology.Id)))
            {
                form.LinksSubjectToTechnology = true;
                if (!IsNew(form.Subject)) form.Notes[PaperField.SubjectCode] = $"{form.Subject.Code} is added to the subjects of {form.Technology.Name} when you save.";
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

    /// <summary>A subject the records do not have yet: its name and marks come from the form, its passing marks from a person.</summary>
    private static void NewSubject(CheckedForm form, string code, string? name, string? passing, Action<PaperField, string> issue)
    {
        if (code.Length > 20 || !CodePattern().IsMatch(code)) { issue(PaperField.SubjectCode, "Enter the subject code as printed, in at most 20 letters, numbers and . / _ -."); return; }
        if (name is null || name.Length > 150) { issue(PaperField.SubjectName, $"Enter the name of {code} as printed, in at most 150 characters: it is a new subject."); return; }
        if (form.TotalMarks <= 0) return;
        // Passing marks are never printed on a paper and never guessed (PBTE rule): a person enters them.
        if (passing is null) { issue(PaperField.PassingMarks, $"{code} is a new subject: enter its passing marks. They are not printed on the paper."); return; }
        if (!decimal.TryParse(passing, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var pass) || pass <= 0 || pass > form.TotalMarks || decimal.Round(pass, 2) != pass)
        { issue(PaperField.PassingMarks, $"Enter passing marks above 0 and at most {form.TotalMarks:0.##}, with at most two decimal places."); return; }
        form.Subject = new Subject { Code = code, Name = name, MaximumMarks = form.TotalMarks, PassingMarks = pass };
        form.Notes[PaperField.SubjectCode] = $"New subject: {code} {name} ({form.TotalMarks:0.##} marks, passing {pass:0.##}) is added to the official records when you save.";
    }

    /// <summary>"2026-27" and "2026/2027" become "2026-2027"; anything else is not a session.</summary>
    internal static string? SessionName(string text)
    {
        var match = SessionPattern().Match(text);
        if (!match.Success) return null;
        var first = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        var second = match.Groups[2].Value.Length == 2 ? first / 100 * 100 + int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture) : int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
        return first is >= 2000 and <= 2100 && second == first + 1 ? $"{first}-{second}" : null;
    }

    /// <summary>The initials of the name, "Information Technology" giving "IT", numbered when taken.</summary>
    internal static string TechnologyCode(string name, IEnumerable<string> taken)
    {
        var words = Regex.Matches(name, "[A-Za-z0-9]+").Select(m => m.Value).Where(w => !Regex.IsMatch(w, "^(and|of|the|for|in)$", RegexOptions.IgnoreCase)).ToList();
        var code = words.Count > 1 ? string.Concat(words.Select(w => char.ToUpperInvariant(w[0]))) : string.Concat(words).ToUpperInvariant();
        code = code.Length > 16 ? code[..16] : code.Length == 0 ? "TECH" : code;
        var used = taken.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var result = code;
        for (var n = 2; used.Contains(result); n++) result = $"{code}{n}";
        return result;
    }

    public static string DescribeCentres(List<string> centres) => centres.Count == 0 ? AllCentres : string.Join("; ", centres);

    /// <summary>Compares letters and digits only, so "MATH 113" equals "MATH-113".</summary>
    internal static bool Same(string a, string b) => string.Equals(Plain(a), Plain(b), StringComparison.OrdinalIgnoreCase);
    private static string Plain(string text) => string.Concat(text.Where(char.IsLetterOrDigit));
    private static string WithoutSuffix(string technology) => SuffixPattern().Replace(technology.Trim(), "");

    [GeneratedRegex(@"\s+(technology|trade)$", RegexOptions.IgnoreCase)] private static partial Regex SuffixPattern();
    [GeneratedRegex(@"^[A-Z0-9][A-Z0-9 ./_-]{0,29}$")] private static partial Regex TypePattern();
    [GeneratedRegex(@"^[A-Z0-9][A-Z0-9 ./_-]*$")] private static partial Regex CodePattern();
    [GeneratedRegex(@"^\s*(\d{4})\s*[-/]\s*(\d{4}|\d{2})\s*$")] private static partial Regex SessionPattern();
}
