using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using FluentValidation;
using FluentValidation.Results;
using GradeX.Application.Common;
using GradeX.Application.Features.Scanning;
using GradeX.Application.Features.Users;
using GradeX.Application.Security;
using GradeX.Domain.Auditing;
using GradeX.Domain.Checking;
using GradeX.Domain.Identity;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GradeX.Application.Features.Checking;

// Step 2 of the three-step checking flow (user decision, 2026-12-30): the question paper of a subject is uploaded only as the
// reference for checking. No examination form and no typed questions: the questions are read on this server (local OCR and the
// rule-based reader), and a person confirms those read with less than 85% confidence. The paper never leaves the server as a file;
// only its question text goes to the AI marker with the inside pages.

public sealed record CheckingQuestionDto(int Id, int Sequence, string Part, int? PartAttemptCount, string Number, string Text, decimal Marks, double Confidence,
    string? ReviewReason, bool Checked, bool Corrected);

public sealed record CheckingPaperDto(int Id, string Number, string SubjectCode, string? ExaminationName, int Version, CheckingPaperStatus Status, string FileName,
    string ContentType, int PageCount, string? Engine, string? ReadError, string? Instructions, IReadOnlyList<CheckingQuestionDto> Questions, decimal TotalMarks,
    int ToCheck, DateTime UploadedAt, string? UploadedBy, DateTime? ReadyAt, string? ReadyBy, bool CanChange, byte[] RowVersion);

/// <summary>The newest question paper of a subject and examination that is being read, in review or ready; null when there is none.</summary>
public sealed record FindCheckingPaperQuery(string SubjectCode, string? ExaminationName) : IRequest<CheckingPaperDto?>;
public sealed record GetCheckingPaperQuery(int Id) : IRequest<CheckingPaperDto>;
public sealed record GetCheckingPaperFileQuery(int Id) : IRequest<StoredImageDto>;

/// <summary>Stores the file encrypted and queues it to be read. Replace: a paper of the same subject and examination exists and this one takes its place once confirmed.</summary>
public sealed record UploadCheckingPaperCommand(string SubjectCode, string? ExaminationName, bool Replace, UploadFileInput File) : IRequest<CheckingPaperDto>;

public sealed record CheckingQuestionInput(int Id, string Text, decimal Marks, bool Checked);
/// <summary>Makes the paper the checking reference of its subject. Questions read with less than 85% confidence must be checked or corrected.</summary>
public sealed record ConfirmCheckingPaperCommand(int Id, IReadOnlyList<CheckingQuestionInput> Questions, string? Instructions, byte[] RowVersion) : IRequest<CheckingPaperDto>;

/// <summary>Reads the longest waiting question paper. Returns false when nothing is waiting. Sent by the background worker only.</summary>
public sealed record ReadNextCheckingPaperCommand : IRequest<bool>;
/// <summary>Nothing to do on start: a paper whose reading was cut off is still Reading and is read again.</summary>
public sealed record RequeueCheckingPapersCommand : IRequest;

internal sealed class UploadCheckingPaperValidator : AbstractValidator<UploadCheckingPaperCommand>
{
    public UploadCheckingPaperValidator()
    {
        RuleFor(c => c.SubjectCode).NotEmpty().MaximumLength(30).Matches(CheckingRules.SubjectCodePattern()).WithMessage("Use the subject code as printed, such as CIT-214.");
        RuleFor(c => c.ExaminationName).MaximumLength(150);
    }
}

internal sealed class ConfirmCheckingPaperValidator : AbstractValidator<ConfirmCheckingPaperCommand>
{
    public ConfirmCheckingPaperValidator()
    {
        RuleFor(c => c.Questions).NotEmpty().WithMessage("The paper has no questions to confirm.")
            .Must(q => q is null || q.Select(x => x.Id).Distinct().Count() == q.Count).WithMessage("Each question can be sent once.");
        RuleForEach(c => c.Questions).ChildRules(q =>
        {
            q.RuleFor(x => x.Text).NotEmpty().WithMessage("Enter the text of the question.").MaximumLength(4000);
            q.RuleFor(x => x.Marks).GreaterThan(0).WithMessage("Enter the marks of the question.").LessThanOrEqualTo(1000)
                .Must(m => decimal.Round(m, 2) == m).WithMessage("Use at most two decimals.");
        });
        RuleFor(c => c.Instructions).MaximumLength(1000);
        RuleFor(c => c.RowVersion).NotEmpty();
    }
}

internal sealed class CheckingPaperHandlers(IApplicationDbContext db, IDocumentStorage storage, IDocumentInspector inspector, ITextRecognizer recognizer,
    IPaperInterpreter interpreter, ICheckingPaperQueue queue, AuditService audit, ICurrentUser currentUser, TimeProvider clock, ILogger<CheckingPaperHandlers> logger) :
    IRequestHandler<FindCheckingPaperQuery, CheckingPaperDto?>, IRequestHandler<GetCheckingPaperQuery, CheckingPaperDto>,
    IRequestHandler<GetCheckingPaperFileQuery, StoredImageDto>, IRequestHandler<UploadCheckingPaperCommand, CheckingPaperDto>,
    IRequestHandler<ConfirmCheckingPaperCommand, CheckingPaperDto>, IRequestHandler<ReadNextCheckingPaperCommand, bool>, IRequestHandler<RequeueCheckingPapersCommand>
{
    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(10);
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<CheckingPaperDto?> Handle(FindCheckingPaperQuery q, CancellationToken ct)
    {
        var id = await CheckingRules.OpenPapers(db, CheckingRules.SubjectCode(q.SubjectCode), q.ExaminationName.NullIfBlank())
            .OrderByDescending(p => p.Id).Select(p => (int?)p.Id).FirstOrDefaultAsync(ct);
        return id is null ? null : await DetailAsync(id.Value, ct);
    }

    public Task<CheckingPaperDto> Handle(GetCheckingPaperQuery q, CancellationToken ct) => DetailAsync(q.Id, ct);

    public async Task<StoredImageDto> Handle(GetCheckingPaperFileQuery q, CancellationToken ct)
    {
        var paper = await db.CheckingQuestionPapers.AsNoTracking().Where(p => p.Id == q.Id).Select(p => new { p.StorageKey, p.ContentType, p.FileName })
            .FirstOrDefaultAsync(ct) ?? throw new NotFoundException("Question paper");
        return new StoredImageDto(await storage.ReadAsync(paper.StorageKey, ct), paper.ContentType, paper.FileName);
    }

    public async Task<CheckingPaperDto> Handle(UploadCheckingPaperCommand c, CancellationToken ct)
    {
        var (subject, examination) = (CheckingRules.SubjectCode(c.SubjectCode), c.ExaminationName.NullIfBlank());
        var file = c.File;
        if (file.Content.Length == 0) throw new BusinessRuleException("The file is empty.");
        if (file.Content.Length > CheckingRules.MaximumPaperBytes) throw new BusinessRuleException("The question paper is larger than 20 MB.");
        var info = inspector.Inspect(file.Content);

        var open = await CheckingRules.OpenPapers(db, subject, examination).ToListAsync(ct);
        if (open.Count > 0 && !c.Replace)
            throw new ConflictException($"{subject} already has a question paper ({open.OrderByDescending(p => p.Id).First().Number}). Use it, or choose Replace to upload a new one.");
        var hash = Convert.ToHexString(SHA256.HashData(file.Content)).ToLowerInvariant();
        if (open.Any(p => p.Sha256 == hash)) throw new ConflictException("This file is already the question paper of this subject.");

        var key = await storage.SaveAsync(file.Content, ct);
        var version = await db.CheckingQuestionPapers.Where(p => p.SubjectCode == subject && p.ExaminationName == examination).MaxAsync(p => (int?)p.Version, ct) ?? 0;
        var paper = new CheckingQuestionPaper
        {
            SubjectCode = subject, ExaminationName = examination, Version = version + 1, FileName = ScanUploads.CleanName(file.FileName), ContentType = info.ContentType,
            SizeBytes = file.Content.LongLength, PageCount = info.PageCount, Sha256 = hash, StorageKey = key
        };
        // A paper still in review gives way at once; a ready one stays the reference until the new one is confirmed.
        foreach (var old in open.Where(p => p.Status != CheckingPaperStatus.Ready))
            (old.Status, old.ReplacedAt, old.ReplacedBy) = (CheckingPaperStatus.Replaced, Now, currentUser.RequireUserId());
        db.CheckingQuestionPapers.Add(paper);
        try
        {
            await db.InTransactionAsync(async () =>
            {
                await db.SaveChangesAsync(ct);
                paper.Number = $"QP-{Now:yyyy}-{paper.Id:D5}";
                audit.AddFor(paper, AuditActions.CheckingPaperUploaded, $"Uploaded question paper {paper.Number} for {subject} as the checking reference.",
                    new { paper.FileName, paper.PageCount, paper.Version, examination, replaces = open.Select(p => p.Number) });
                await db.SaveChangesAsync(ct);
            }, ct);
        }
        catch
        {
            storage.Delete(key);
            throw;
        }
        queue.Notify();
        return await DetailAsync(paper.Id, ct);
    }

    public async Task<CheckingPaperDto> Handle(ConfirmCheckingPaperCommand c, CancellationToken ct)
    {
        var paper = await db.CheckingQuestionPapers.Include(p => p.Questions).FirstOrDefaultAsync(p => p.Id == c.Id, ct) ?? throw new NotFoundException("Question paper");
        if (paper.Status != CheckingPaperStatus.Review)
            throw new BusinessRuleException(paper.Status switch
            {
                CheckingPaperStatus.Reading => "The paper is still being read. Wait a moment.",
                CheckingPaperStatus.Ready => $"{paper.Number} is already confirmed and locked.",
                CheckingPaperStatus.Failed => "This paper could not be read. Upload it again.",
                _ => $"{paper.Number} was replaced by a newer upload."
            });
        paper.EnsureUnchanged(c.RowVersion);
        var sent = c.Questions.ToDictionary(q => q.Id);
        if (paper.Questions.Count == 0) throw new BusinessRuleException("No questions were found on this paper. Upload a clearer scan.");
        var problems = new List<ValidationFailure>();
        foreach (var q in paper.Questions.OrderBy(q => q.Sequence))
        {
            if (!sent.TryGetValue(q.Id, out var input)) { problems.Add(new($"Q{q.Sequence}", $"Question {q.Number} is missing from what was sent.")); continue; }
            var corrected = input.Text.Trim() != q.Text || input.Marks != q.Marks;
            if (q.Confidence < CheckingRules.Reliable && !corrected && !input.Checked)
                problems.Add(new($"Q{q.Sequence}", $"Question {q.Number} was read with {q.Confidence:P0} confidence. Check it against the paper and tick Checked, or correct it."));
        }
        if (sent.Keys.Except(paper.Questions.Select(q => q.Id)).Any()) problems.Add(new("Questions", "A question that is not on this paper was sent."));
        if (problems.Count > 0) throw new ValidationException(problems);

        foreach (var q in paper.Questions)
        {
            var input = sent[q.Id];
            var text = input.Text.Trim();
            q.Corrected = text != q.Text || input.Marks != q.Marks;
            (q.Text, q.Marks, q.Checked) = (text, input.Marks, input.Checked || q.Corrected);
        }
        paper.Instructions = c.Instructions.NullIfBlank() ?? paper.Instructions;
        var previous = await db.CheckingQuestionPapers.Where(p => p.Id != paper.Id && p.SubjectCode == paper.SubjectCode && p.ExaminationName == paper.ExaminationName
            && p.Status == CheckingPaperStatus.Ready).ToListAsync(ct);
        try
        {
            // The questions first, then the old reference, then the status: a ready paper is locked by the database.
            await db.InTransactionAsync(async () =>
            {
                await db.SaveChangesAsync(ct);
                foreach (var old in previous) (old.Status, old.ReplacedAt, old.ReplacedBy) = (CheckingPaperStatus.Replaced, Now, currentUser.RequireUserId());
                await db.SaveChangesAsync(ct);
                (paper.Status, paper.ReadyAt, paper.ReadyBy) = (CheckingPaperStatus.Ready, Now, currentUser.RequireUserId());
                audit.AddFor(paper, AuditActions.CheckingPaperReady, $"Confirmed question paper {paper.Number} of {paper.SubjectCode} as the checking reference.", new
                {
                    questions = paper.Questions.Count, total = paper.Questions.Sum(q => q.Marks), corrected = paper.Questions.Count(q => q.Corrected),
                    replaces = previous.Select(p => p.Number)
                });
                await db.SaveChangesAsync(ct);
            }, ct);
        }
        catch (DbUpdateException ex) when (ex is not DbUpdateConcurrencyException)
        {
            throw new ConflictException("Another question paper of this subject was confirmed just now. Reload and check.");
        }
        return await DetailAsync(paper.Id, ct);
    }

    public Task Handle(RequeueCheckingPapersCommand request, CancellationToken ct) => Task.CompletedTask;

    public async Task<bool> Handle(ReadNextCheckingPaperCommand request, CancellationToken ct)
    {
        var paper = await db.CheckingQuestionPapers.Include(p => p.Questions).Where(p => p.Status == CheckingPaperStatus.Reading)
            .OrderBy(p => p.Id).FirstOrDefaultAsync(ct);
        if (paper is null) return false;
        var watch = Stopwatch.StartNew();
        try
        {
            using var limited = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limited.CancelAfter(Limit);
            var text = await recognizer.ReadAsync(await storage.ReadAsync(paper.StorageKey, ct), paper.ContentType, limited.Token);
            if (!text.Pages.SelectMany(p => p.Lines).Any()) throw new BusinessRuleException("No text could be read from this file. Upload a clearer scan.");
            var parts = interpreter.ReadQuestions(text);
            paper.Questions.Clear();
            paper.Questions.AddRange(CheckingRules.Questions(parts));
            if (paper.Questions.Count == 0) throw new BusinessRuleException("No questions were found on this paper. Upload a clearer scan, or a PDF of the paper.");
            paper.Engine = text.Engine.Length > 100 ? text.Engine[..100] : text.Engine;
            paper.Instructions = string.Join(' ', parts.Select(p => p.Instructions).Where(i => !string.IsNullOrWhiteSpace(i))) is { Length: > 0 } instructions
                ? instructions.Length > 1000 ? instructions[..1000] : instructions : null;
            (paper.Status, paper.ReadError) = (CheckingPaperStatus.Review, null);
            audit.AddFor(paper, AuditActions.CheckingPaperRead, $"Read {paper.Questions.Count} questions from question paper {paper.Number}.", new
            {
                paper.Engine, toCheck = paper.Questions.Count(q => q.Confidence < CheckingRules.Reliable)
            });
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Reading checking question paper {PaperId} failed", paper.Id);
            paper.Questions.Clear();
            (paper.Status, paper.ReadError) = (CheckingPaperStatus.Failed, ex switch
            {
                BusinessRuleException => ex.Message,
                OperationCanceledException => "Reading took too long. Upload a smaller or clearer file.",
                _ => "This file could not be read. Upload it again, or a clearer scan."
            });
        }
        paper.ReadMilliseconds = (int)Math.Min(int.MaxValue, watch.ElapsedMilliseconds);
        await db.SaveChangesAsync(ct);
        return true;
    }

    private async Task<CheckingPaperDto> DetailAsync(int id, CancellationToken ct)
    {
        var canChange = currentUser.Permissions.Contains(Permissions.CheckingUpload);
        var paper = await db.CheckingQuestionPapers.AsNoTracking().Where(p => p.Id == id).Select(p => new
        {
            Paper = p, UploadedBy = db.Users.Where(u => u.Id == p.CreatedBy).Select(u => u.FullName).FirstOrDefault(),
            ReadyBy = db.Users.Where(u => u.Id == p.ReadyBy).Select(u => u.FullName).FirstOrDefault()
        }).FirstOrDefaultAsync(ct) ?? throw new NotFoundException("Question paper");
        var p = paper.Paper;
        var questions = await db.CheckingQuestions.AsNoTracking().Where(q => q.CheckingQuestionPaperId == id).OrderBy(q => q.Sequence)
            .Select(q => new CheckingQuestionDto(q.Id, q.Sequence, q.Part, q.PartAttemptCount, q.Number, q.Text, q.Marks, q.Confidence, q.ReviewReason, q.Checked, q.Corrected))
            .ToListAsync(ct);
        var total = CheckingRules.Total(questions.Select(q => new MarkLine(q.Part, q.PartAttemptCount, q.Marks, q.Marks))).Maximum;
        return new CheckingPaperDto(p.Id, p.Number, p.SubjectCode, p.ExaminationName, p.Version, p.Status, p.FileName, p.ContentType, p.PageCount, p.Engine, p.ReadError,
            p.Instructions, questions, total, p.Status == CheckingPaperStatus.Review ? questions.Count(q => q.Confidence < CheckingRules.Reliable && !q.Checked) : 0,
            p.CreatedAt, paper.UploadedBy, p.ReadyAt, paper.ReadyBy, canChange && p.Status == CheckingPaperStatus.Review, p.RowVersion);
    }
}

/// <summary>One question's marks for adding up: its part, how many of the part count, the marks given and the most it can earn.</summary>
public sealed record MarkLine(string Part, int? PartAttemptCount, decimal Marks, decimal Maximum);

/// <summary>The rules of the three-step checking flow. Pure where it can be, so they are unit tested.</summary>
public static partial class CheckingRules
{
    /// <summary>Below this a person must check a value (project rule: 85%).</summary>
    public const double Reliable = 0.85;
    public const int MaximumPaperBytes = 20 * 1024 * 1024;
    public const int MaximumPagesBytes = 100 * 1024 * 1024;
    public const string Basis = "Marked by the AI from the questions of the paper only: there is no approved answer key or rubric. A person checks every mark.";

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9 ./-]{0,29}$")] public static partial Regex SubjectCodePattern();

    public static string SubjectCode(string code) => Regex.Replace(code.Trim(), @"\s+", " ").ToUpperInvariant();

    /// <summary>Papers of a subject and examination that are not replaced or failed.</summary>
    public static IQueryable<CheckingQuestionPaper> OpenPapers(IApplicationDbContext db, string subject, string? examination) =>
        db.CheckingQuestionPapers.Where(p => p.SubjectCode == subject && p.ExaminationName == examination
            && (p.Status == CheckingPaperStatus.Reading || p.Status == CheckingPaperStatus.Review || p.Status == CheckingPaperStatus.Ready));

    /// <summary>
    /// The questions to mark, from what the paper reader found: each top-level question with its sub-parts in its text. Its marks are
    /// those printed for it, or else the sum of its sub-parts; 0 when none could be read, for a person to fill in.
    /// </summary>
    public static List<CheckingQuestion> Questions(IReadOnlyList<ReadPart> parts)
    {
        var list = new List<CheckingQuestion>();
        foreach (var part in parts)
            foreach (var q in part.Questions)
            {
                var children = Flatten(q.Children).ToList();
                var marks = q.Marks > 0 ? q.Marks : children.Sum(c => c.Marks);
                var text = string.Join("\n", new[] { q.Text.Trim() }.Concat(children.Select(c => $"{c.Number} {c.Text.Trim()}{(c.Marks > 0 ? $" ({c.Marks:0.##} marks)" : "")}"))
                    .Where(t => t.Length > 0));
                var confidence = Math.Clamp(children.Select(c => c.Confidence).Append(q.Confidence).Min(), 0, 1);
                var reasons = children.Select(c => c.ReviewReason).Prepend(q.ReviewReason).Where(r => !string.IsNullOrWhiteSpace(r)).Distinct().ToList();
                if (marks <= 0) { reasons.Add("The marks could not be read. Enter them from the paper."); confidence = Math.Min(confidence, 0.5); }
                var reason = string.Join(' ', reasons);
                list.Add(new CheckingQuestion
                {
                    Sequence = list.Count + 1, Part = Cut(part.Title.Trim() is { Length: > 0 } title ? title : "Questions", 100), PartAttemptCount = part.AttemptCount is > 0 ? part.AttemptCount : null,
                    Number = Cut(q.Number.Trim() is { Length: > 0 } number ? number : $"{list.Count + 1}", 20), Text = Cut(text.Length > 0 ? text : "(The text could not be read.)", 4000),
                    Marks = Math.Max(0, Math.Round(marks, 2)), Confidence = Math.Round(confidence, 4), ReviewReason = reason.Length == 0 ? null : Cut(reason, 500)
                });
            }
        return list;

        static IEnumerable<ReadQuestion> Flatten(IEnumerable<ReadQuestion> questions) => questions.SelectMany(c => Flatten(c.Children).Prepend(c));
    }

    /// <summary>
    /// The total of a paper and the most it can earn. Where a part says "attempt any N" and more were answered, only the N highest
    /// marks count (user decision, 2026-12-22); the maximum counts the N highest maxima of that part.
    /// </summary>
    public static (decimal Marks, decimal Maximum) Total(IEnumerable<MarkLine> lines)
    {
        decimal marks = 0, maximum = 0;
        foreach (var part in lines.GroupBy(l => l.Part))
        {
            var attempt = part.Select(l => l.PartAttemptCount).FirstOrDefault(a => a is > 0);
            var count = attempt is { } n && n < part.Count() ? n : part.Count();
            marks += part.Select(l => l.Marks).OrderDescending().Take(count).Sum();
            maximum += part.Select(l => l.Maximum).OrderDescending().Take(count).Sum();
        }
        return (marks, maximum);
    }

    private static string Cut(string text, int length) => text.Length > length ? text[..length] : text;
}
