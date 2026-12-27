using System.Security.Cryptography;
using System.Text.Json;
using FluentValidation;
using GradeX.Application.Common;
using GradeX.Application.Features.Approvals;
using GradeX.Application.Features.PaperUploads;
using GradeX.Application.Features.Users;
using GradeX.Application.Security;
using GradeX.Domain.Academics;
using GradeX.Domain.Auditing;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GradeX.Application.Features.Marking;

public sealed record AnswerKeyFileDto(int Id, int AnswerKeyId, string FileName, long SizeBytes, int PageCount, AnswerKeyFileStatus Status, string? Error, string? Engine,
    decimal? MeanConfidence, DateTime UploadedAt, string? UploadedBy, DateTime? ReadAt, int Found, int Used);
/// <summary>NeedsReview: read below 85% confidence, so a person must compare it with the file before it is used. Current: the answer the draft key holds now.</summary>
public sealed record AnswerKeySuggestionDto(int Id, int QuestionId, string Number, string QuestionText, AnswerType AnswerType, string Text, decimal? NumericalAnswer, string? Unit,
    decimal Confidence, int? Page, string? Note, bool NeedsReview, DateTime? UsedAt, string? UsedBy, string? Current);
/// <summary>Missing: questions of the paper the file gave no answer for.</summary>
public sealed record AnswerKeyFileDetailDto(AnswerKeyFileDto File, DocumentStatus KeyStatus, IReadOnlyList<AnswerKeySuggestionDto> Suggestions, IReadOnlyList<string> Missing);

public sealed record GetAnswerKeyFilesQuery(int AnswerKeyId) : IRequest<IReadOnlyList<AnswerKeyFileDto>>;
public sealed record GetAnswerKeyFileQuery(int Id) : IRequest<AnswerKeyFileDetailDto>;
public sealed record GetAnswerKeyFilePageQuery(int Id, int Page) : IRequest<byte[]>;
public sealed record DownloadAnswerKeyFileQuery(int Id) : IRequest<StoredFileDto>;
/// <summary>Stores the official answers of a draft key and queues the file to be read on this server.</summary>
public sealed record UploadAnswerKeyFileCommand(int AnswerKeyId, string FileName, byte[] Content) : IRequest<int>;
public sealed record ReadAnswerKeyFileAgainCommand(int Id) : IRequest;
/// <summary>Text is the answer as the person accepts it. Checked: they compared it with the file; required below 85% confidence.</summary>
public sealed record UseSuggestionInput(int SuggestionId, string Text, decimal? NumericalAnswer, string? Unit, bool Checked);
/// <summary>Writes the chosen answers into the draft key. Every other part of an answer already there is kept.</summary>
public sealed record UseAnswerKeySuggestionsCommand(int Id, IReadOnlyList<UseSuggestionInput> Answers) : IRequest<int>;
/// <summary>Reads the longest waiting file. Sent by the background worker only.</summary>
public sealed record ReadNextAnswerKeyFileCommand : IRequest<bool>;
public sealed record RequeueInterruptedAnswerKeyFilesCommand : IRequest;

internal sealed class UploadAnswerKeyFileValidator : AbstractValidator<UploadAnswerKeyFileCommand>
{
    public UploadAnswerKeyFileValidator()
    {
        RuleFor(c => c.Content).NotEmpty().WithMessage("The file is empty.");
        RuleFor(c => c.Content).Must(x => x.Length <= UploadPaperValidator.MaximumBytes).When(c => c.Content is not null).WithMessage("The file is larger than 20 MB.");
    }
}
internal sealed class UseAnswerKeySuggestionsValidator : AbstractValidator<UseAnswerKeySuggestionsCommand>
{
    public UseAnswerKeySuggestionsValidator()
    {
        RuleFor(c => c.Answers).NotEmpty().WithMessage("Choose at least one answer to use.");
        RuleForEach(c => c.Answers).ChildRules(a =>
        {
            a.RuleFor(x => x.Text).NotEmpty().WithMessage("An answer cannot be empty.").MaximumLength(8000);
            a.RuleFor(x => x.Unit).MaximumLength(30);
            a.RuleFor(x => x.NumericalAnswer).PrecisionScale(18, 6, true).WithMessage("Use at most 12 digits before and 6 after the decimal point.");
        });
        RuleFor(c => c.Answers).Must(a => a.Select(x => x.SuggestionId).Distinct().Count() == a.Count).When(c => c.Answers is not null).WithMessage("An answer was sent twice.");
    }
}

internal sealed class AnswerKeyFileHandlers(IApplicationDbContext db, MarkingSupport support, IDocumentStorage storage, IDocumentInspector inspector, ITextRecognizer recognizer,
    IAnswerKeyInterpreter interpreter, IAnswerKeyReadingQueue queue, ApprovalWorkflow workflow, AuditService audit, ICurrentUser currentUser, TimeProvider clock,
    ILogger<AnswerKeyFileHandlers> logger) :
    IRequestHandler<GetAnswerKeyFilesQuery, IReadOnlyList<AnswerKeyFileDto>>, IRequestHandler<GetAnswerKeyFileQuery, AnswerKeyFileDetailDto>,
    IRequestHandler<GetAnswerKeyFilePageQuery, byte[]>, IRequestHandler<DownloadAnswerKeyFileQuery, StoredFileDto>, IRequestHandler<UploadAnswerKeyFileCommand, int>,
    IRequestHandler<ReadAnswerKeyFileAgainCommand>, IRequestHandler<UseAnswerKeySuggestionsCommand, int>,
    IRequestHandler<ReadNextAnswerKeyFileCommand, bool>, IRequestHandler<RequeueInterruptedAnswerKeyFilesCommand>
{
    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(10);
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<IReadOnlyList<AnswerKeyFileDto>> Handle(GetAnswerKeyFilesQuery q, CancellationToken ct)
    {
        if (!await db.AnswerKeys.AnyAsync(k => k.Id == q.AnswerKeyId, ct)) throw new NotFoundException("Answer key");
        return await Files(db.AnswerKeyFiles.Where(f => f.AnswerKeyId == q.AnswerKeyId).OrderByDescending(f => f.Id)).ToListAsync(ct);
    }

    private IQueryable<AnswerKeyFileDto> Files(IQueryable<AnswerKeyFile> files) => files.AsNoTracking().Select(f => new AnswerKeyFileDto(f.Id, f.AnswerKeyId, f.FileName, f.SizeBytes, f.PageCount,
        f.Status, f.Error, f.Engine, f.MeanConfidence, f.CreatedAt, db.Users.Where(u => u.Id == f.CreatedBy).Select(u => u.FullName).FirstOrDefault(), f.ReadAt,
        f.Suggestions.Count, f.Suggestions.Count(s => s.UsedAt != null)));

    public async Task<AnswerKeyFileDetailDto> Handle(GetAnswerKeyFileQuery q, CancellationToken ct)
    {
        var file = await Files(db.AnswerKeyFiles.Where(f => f.Id == q.Id)).FirstOrDefaultAsync(ct) ?? throw new NotFoundException("Answer key file");
        var key = await db.AnswerKeys.AsNoTracking().Include(k => k.Items).FirstAsync(k => k.Id == file.AnswerKeyId, ct);
        var paper = await support.LoadPaperVersionAsync(key.PaperVersionId, ct);
        var suggestions = await db.AnswerKeySuggestions.AsNoTracking().Where(s => s.FileId == q.Id).ToListAsync(ct);
        var users = suggestions.Where(s => s.UsedBy != null).Select(s => s.UsedBy!.Value).Distinct().ToList();
        var names = await db.Users.Where(u => users.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName, ct);
        var items = key.Items.ToDictionary(i => i.QuestionId);
        var rows = new List<AnswerKeySuggestionDto>();
        var missing = new List<string>();
        foreach (var question in PaperRules.Leaves(paper))
        {
            var s = suggestions.FirstOrDefault(x => x.QuestionId == question.Id);
            if (s is null) { missing.Add(PaperRules.FullNumber(question)); continue; }
            rows.Add(new AnswerKeySuggestionDto(s.Id, question.Id, PaperRules.FullNumber(question), question.Text, question.AnswerType, s.Text, s.NumericalAnswer, s.Unit,
                s.Confidence, s.Page, s.Note, s.Confidence < AnswerKeySuggestion.ReviewBelow, s.UsedAt, s.UsedBy is { } by ? names.GetValueOrDefault(by) : null,
                items.GetValueOrDefault(question.Id)?.ModelAnswer));
        }
        return new AnswerKeyFileDetailDto(file, key.Status, rows, file.Status == AnswerKeyFileStatus.NeedsReview ? missing : []);
    }

    public async Task<byte[]> Handle(GetAnswerKeyFilePageQuery q, CancellationToken ct)
    {
        var file = await db.AnswerKeyFiles.AsNoTracking().FirstOrDefaultAsync(f => f.Id == q.Id, ct) ?? throw new NotFoundException("Answer key file");
        if (q.Page < 1 || q.Page > file.PageCount) throw new NotFoundException("Page");
        return inspector.RenderPage(await storage.ReadAsync(file.StorageKey, ct), file.ContentType, q.Page);
    }

    public async Task<StoredFileDto> Handle(DownloadAnswerKeyFileQuery q, CancellationToken ct)
    {
        var file = await db.AnswerKeyFiles.FirstOrDefaultAsync(f => f.Id == q.Id, ct) ?? throw new NotFoundException("Answer key file");
        var content = await storage.ReadAsync(file.StorageKey, ct);
        audit.AddFor(file, AuditActions.AnswerKeyFileOpened, $"Opened the original answer key file {file.FileName}.");
        await db.SaveChangesAsync(ct);
        return new StoredFileDto(content, file.ContentType, file.FileName);
    }

    public async Task<int> Handle(UploadAnswerKeyFileCommand c, CancellationToken ct)
    {
        var key = await db.AnswerKeys.FirstOrDefaultAsync(k => k.Id == c.AnswerKeyId, ct) ?? throw new NotFoundException("Answer key");
        ApprovalWorkflow.EnsureDraft(key);
        var paper = await support.LoadWritablePaperVersionAsync(key.PaperVersionId, ct);
        var info = inspector.Inspect(c.Content);
        var hash = Convert.ToHexString(SHA256.HashData(c.Content));
        if (await db.AnswerKeyFiles.AnyAsync(f => f.AnswerKeyId == key.Id && f.Sha256 == hash, ct)) throw new ConflictException("This file was already uploaded for this answer key.");
        var name = Path.GetFileName((c.FileName ?? "").Replace('\\', '/')).Trim() is { Length: > 0 } n ? (n.Length > 200 ? n[^200..] : n) : "answer-key";
        var stored = await storage.SaveAsync(c.Content, ct);
        try
        {
            var file = new AnswerKeyFile
            {
                AnswerKeyId = key.Id, FileName = name, ContentType = info.ContentType, SizeBytes = c.Content.LongLength, PageCount = info.PageCount, Sha256 = hash,
                StorageKey = stored, Status = AnswerKeyFileStatus.Queued
            };
            db.AnswerKeyFiles.Add(file);
            // Uploading the official answers is work on the key: whoever does it cannot approve it.
            workflow.Record(key, DocumentEventType.Edited, $"Uploaded the official answers file {name}");
            await db.SaveNewAsync(audit, file, AuditActions.AnswerKeyFileUploaded,
                $"Uploaded the official answers {name} for answer key version {key.VersionNumber} of {paper.Paper.Title}.", new { info.PageCount, file.SizeBytes, hash }, ct);
            queue.Notify();
            return file.Id;
        }
        catch { storage.Delete(stored); throw; }
    }

    public async Task Handle(ReadAnswerKeyFileAgainCommand c, CancellationToken ct)
    {
        var file = await db.AnswerKeyFiles.Include(f => f.AnswerKey).FirstOrDefaultAsync(f => f.Id == c.Id, ct) ?? throw new NotFoundException("Answer key file");
        ApprovalWorkflow.EnsureDraft(file.AnswerKey);
        if (file.Status is AnswerKeyFileStatus.Queued or AnswerKeyFileStatus.Processing) throw new BusinessRuleException("This file is already waiting to be read.");
        (file.Status, file.Error) = (AnswerKeyFileStatus.Queued, null);
        audit.AddFor(file, AuditActions.AnswerKeyFileUploaded, $"Asked for {file.FileName} to be read again. Answers already used are kept.");
        await db.SaveChangesAsync(ct);
        queue.Notify();
    }

    public async Task<int> Handle(UseAnswerKeySuggestionsCommand c, CancellationToken ct)
    {
        var file = await db.AnswerKeyFiles.Include(f => f.Suggestions).FirstOrDefaultAsync(f => f.Id == c.Id, ct) ?? throw new NotFoundException("Answer key file");
        var key = await db.AnswerKeys.Include(k => k.Items).FirstAsync(k => k.Id == file.AnswerKeyId, ct);
        ApprovalWorkflow.EnsureDraft(key);
        var paper = await support.LoadWritablePaperVersionAsync(key.PaperVersionId, ct);
        var numbers = new List<string>();
        foreach (var input in c.Answers)
        {
            var suggestion = file.Suggestions.FirstOrDefault(s => s.Id == input.SuggestionId) ?? throw new NotFoundException("Suggested answer");
            var question = MarkingSupport.FindLeaf(paper, suggestion.QuestionId);
            var number = PaperRules.FullNumber(question);
            if (suggestion.Confidence < AnswerKeySuggestion.ReviewBelow && !input.Checked)
                throw new BusinessRuleException($"The answer to question {number} was read with low confidence. Compare it with the file and mark it as checked before using it.");
            var item = key.Items.FirstOrDefault(i => i.QuestionId == question.Id);
            if (item is null) key.Items.Add(item = new AnswerKeyItem { QuestionId = question.Id, ModelAnswer = "" });
            item.ModelAnswer = input.Text.Trim();
            if (question.AnswerType == AnswerType.Numerical && input.NumericalAnswer is not null)
                (item.NumericalAnswer, item.Unit) = (input.NumericalAnswer, input.Unit.NullIfBlank() ?? item.Unit);
            (suggestion.UsedAt, suggestion.UsedBy) = (Now, currentUser.RequireUserId());
            numbers.Add(number);
        }
        key.ContentUpdatedAt = Now;
        var list = numbers.Count <= 10 ? string.Join(", ", numbers) : $"{string.Join(", ", numbers.Take(10))} and {numbers.Count - 10} more";
        workflow.Record(key, DocumentEventType.Edited, $"Used the answers to questions {list} from the uploaded file {file.FileName}");
        audit.AddFor(key, AuditActions.AnswerKeyFileUsed, $"Used {numbers.Count} answers read from {file.FileName} in answer key version {key.VersionNumber} of {paper.Paper.Title}.",
            new { file = file.Id, questions = numbers });
        await db.SaveChangesAsync(ct);
        return numbers.Count;
    }

    public async Task Handle(RequeueInterruptedAnswerKeyFilesCommand request, CancellationToken ct)
    {
        foreach (var file in await db.AnswerKeyFiles.Where(f => f.Status == AnswerKeyFileStatus.Processing).ToListAsync(ct)) file.Status = AnswerKeyFileStatus.Queued;
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> Handle(ReadNextAnswerKeyFileCommand request, CancellationToken ct)
    {
        var file = await db.AnswerKeyFiles.Include(f => f.Suggestions).Include(f => f.AnswerKey).Where(f => f.Status == AnswerKeyFileStatus.Queued).OrderBy(f => f.Id).FirstOrDefaultAsync(ct);
        if (file is null) return false;
        file.Status = AnswerKeyFileStatus.Processing;
        await db.SaveChangesAsync(ct);
        try
        {
            using var limited = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limited.CancelAfter(Limit);
            var paper = await support.LoadPaperVersionAsync(file.AnswerKey.PaperVersionId, ct);
            var text = await recognizer.ReadAsync(await storage.ReadAsync(file.StorageKey, ct), file.ContentType, limited.Token);
            var lines = text.Pages.SelectMany(p => p.Lines).ToList();
            if (lines.Count == 0) throw new BusinessRuleException("No text could be read from this file. Scan it again, or type the answers.");
            var questions = PaperRules.Leaves(paper).Select(q => new KeyQuestion(q.Id, PaperRules.FullNumber(q), q.AnswerType)).ToList();
            var answers = interpreter.ReadAnswers(text, questions);
            if (answers.Count == 0) throw new BusinessRuleException("No question numbers of this paper were found in the file. Check it is the right file, or type the answers.");
            // Answers a person already used stay as they were.
            foreach (var stale in file.Suggestions.Where(s => s.UsedAt is null && answers.All(a => a.QuestionId != s.QuestionId)).ToList()) file.Suggestions.Remove(stale);
            foreach (var answer in answers)
            {
                var suggestion = file.Suggestions.FirstOrDefault(s => s.QuestionId == answer.QuestionId);
                if (suggestion?.UsedAt is not null) continue;
                if (suggestion is null) file.Suggestions.Add(suggestion = new AnswerKeySuggestion { QuestionId = answer.QuestionId, Text = "" });
                (suggestion.Text, suggestion.NumericalAnswer, suggestion.Unit) = (answer.Text, answer.NumericalAnswer, answer.Unit is { Length: > 30 } u ? u[..30] : answer.Unit);
                (suggestion.Confidence, suggestion.Page, suggestion.Note) = (Math.Round((decimal)answer.Confidence, 3), answer.Page, answer.Note is { Length: > 300 } n ? n[..300] : answer.Note);
            }
            (file.Engine, file.MeanConfidence, file.ReadAt) = (text.Engine, Math.Round((decimal)lines.Average(l => l.Confidence), 3), Now);
            (file.Status, file.Error) = (AnswerKeyFileStatus.NeedsReview, null);
            audit.AddFor(file, AuditActions.AnswerKeyFileRead, $"Read {file.FileName}: answers found for {answers.Count} of {questions.Count} questions.",
                new { text.Engine, found = answers.Count, questions = questions.Count, unsure = answers.Count(a => (decimal)a.Confidence < AnswerKeySuggestion.ReviewBelow) });
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Reading answer key file {FileId} failed", file.Id);
            var message = ex switch
            {
                BusinessRuleException => ex.Message,
                OperationCanceledException => "Reading took too long. Upload a smaller or clearer scan, or type the answers.",
                _ => "This file could not be read. Try again, scan it again, or type the answers."
            };
            (file.Status, file.Error, file.ReadAt) = (AnswerKeyFileStatus.Failed, message, Now);
            audit.AddFor(file, AuditActions.AnswerKeyFileReadFailed, $"Could not read {file.FileName}.", new { message });
        }
        await db.SaveChangesAsync(ct);
        return true;
    }
}
