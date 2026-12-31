using System.Text.Json;
using GradeX.Application.Common;
using GradeX.Application.Security;
using GradeX.Domain.Academics;
using GradeX.Domain.Auditing;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GradeX.Application.Features.PaperUploads;

/// <summary>Reads the longest waiting paper. Returns false when nothing is waiting. Sent by the background worker only.</summary>
public sealed record ReadNextPaperCommand : IRequest<bool>;
/// <summary>Puts papers back in the queue whose reading was cut off by a restart.</summary>
public sealed record RequeueInterruptedPapersCommand : IRequest;

internal sealed class ReadPaperHandlers(IApplicationDbContext db, IDocumentStorage storage, ITextRecognizer recognizer, IPaperInterpreter interpreter, PaperFormChecker checker,
    AuditService audit, TimeProvider clock, ILogger<ReadPaperHandlers> logger) : IRequestHandler<ReadNextPaperCommand, bool>, IRequestHandler<RequeueInterruptedPapersCommand>
{
    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(10);
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task Handle(RequeueInterruptedPapersCommand request, CancellationToken ct)
    {
        foreach (var run in await db.PaperExtractions.Include(e => e.PaperUpload).Where(e => e.Status == ExtractionStatus.Processing).ToListAsync(ct))
            (run.Status, run.PaperUpload.Status) = (ExtractionStatus.Queued, PaperUploadStatus.Queued);
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> Handle(ReadNextPaperCommand request, CancellationToken ct)
    {
        var run = await db.PaperExtractions.Include(e => e.PaperUpload).ThenInclude(u => u.Fields).Where(e => e.Status == ExtractionStatus.Queued).OrderBy(e => e.Id).FirstOrDefaultAsync(ct);
        if (run is null) return false;
        var upload = run.PaperUpload;
        (run.Status, run.StartedAt, upload.Status) = (ExtractionStatus.Processing, Now, PaperUploadStatus.Processing);
        await db.SaveChangesAsync(ct);

        try
        {
            using var limited = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limited.CancelAfter(Limit);
            var text = await recognizer.ReadAsync(await storage.ReadAsync(upload.StorageKey, ct), upload.ContentType, limited.Token);
            var lines = text.Pages.SelectMany(p => p.Lines).ToList();
            if (lines.Count == 0) throw new BusinessRuleException("No text could be read from this file. Scan it again, or enter the details by hand.");
            (run.Engine, run.Text, run.MeanConfidence) = (text.Engine, JsonSerializer.Serialize(text), Math.Round((decimal)lines.Average(l => l.Confidence), 3));
            await FillFormAsync(upload, interpreter.ReadFields(text), ct);
            (run.Status, upload.Status, upload.Error) = (ExtractionStatus.Completed, PaperUploadStatus.NeedsReview, null);
            audit.AddFor(upload, AuditActions.PaperExtracted, $"Read the examination details of {upload.FileName}.", new { run.Engine, run.MeanConfidence });
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Reading uploaded paper {UploadId} failed", upload.Id);
            var message = ex switch
            {
                BusinessRuleException => ex.Message,
                OperationCanceledException => "Reading took too long. Upload a smaller or clearer scan, or enter the details by hand.",
                _ => "This file could not be read. Try again, scan it again, or enter the details by hand."
            };
            await FillFormAsync(upload, [], ct);
            (run.Status, run.Error, upload.Status, upload.Error) = (ExtractionStatus.Failed, message, PaperUploadStatus.Failed, message);
            audit.AddFor(upload, AuditActions.PaperExtractionFailed, $"Could not read {upload.FileName}.");
        }
        run.CompletedAt = Now;
        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Values a person entered or confirmed stay as they are; what was read is stored beside them.</summary>
    private async Task FillFormAsync(PaperUpload upload, IReadOnlyList<ReadField> read, CancellationToken ct)
    {
        foreach (var name in Enum.GetValues<PaperField>())
        {
            var field = upload.Fields.FirstOrDefault(f => f.Field == name);
            if (field is null) upload.Fields.Add(field = new PaperUploadField { Field = name });
            // The session, technology and subject code are typed by a person from the paper, never read.
            var found = PaperFormChecker.EnteredByPerson(name) ? null : read.FirstOrDefault(r => r.Field == name);
            if (found is null && field.ExtractedValue is null) continue;
            Set(upload, field, found?.Value, (decimal?)found?.Confidence, found?.Page, found?.Evidence);
        }
        await SuggestAsync(upload, ct);
        upload.FieldsUpdatedAt = Now;
    }

    /// <summary>Uses official spelling, and official records to suggest what the paper does not say. Suggestions need review.</summary>
    private async Task SuggestAsync(PaperUpload upload, CancellationToken ct)
    {
        PaperUploadField Field(PaperField name) => upload.Fields.First(f => f.Field == name);
        void Suggest(PaperField name, string? value, string source, decimal confidence = 0.6m)
        {
            if (value is not null && Field(name) is { Value: null } field) Set(upload, field, value, confidence, null, source, extracted: false);
        }
        Task<CheckedForm> CheckAsync() => checker.CheckAsync(upload.Fields.ToDictionary(f => f.Field, f => f.Value), upload.PaperId, ct);

        if (upload.PaperId is { } paperId)
        {
            const string source = "From the paper this file was uploaded for";
            var paper = await db.Papers.AsNoTracking().Include(p => p.Subject).Include(p => p.Examination).ThenInclude(e => e.AcademicSession).FirstAsync(p => p.Id == paperId, ct);
            var e = paper.Examination;
            foreach (var (name, value) in new (PaperField, string?)[]
            {
                (PaperField.ExaminationName, e.Name), (PaperField.Session, e.AcademicSession.Name), (PaperField.Programme, e.Programme), (PaperField.Board, e.Board),
                (PaperField.SubjectCode, paper.Subject.Code), (PaperField.SubjectName, paper.Subject.Name), (PaperField.PaperType, paper.PaperType),
                (PaperField.ExamDate, paper.ExamDate?.ToString("yyyy-MM-dd")), (PaperField.Centres, e.Board is null ? null : PaperFormChecker.DescribeCentres(e.Centres))
            }) Suggest(name, value, source, 0.95m);
        }
        var form = await CheckAsync();
        if (form.Subject is { } subject)
        {
            Suggest(PaperField.SubjectName, subject.Name, $"From the official record of {subject.Code}", 0.95m);
            if (subject.Technologies.Count == 1)
            {
                var technologyId = subject.Technologies.First().TechnologyId;
                Suggest(PaperField.Technology, await db.Technologies.Where(t => t.Id == technologyId).Select(t => t.Name).FirstAsync(ct), $"The only technology that teaches {subject.Code}");
            }
        }
        if (form.ExamDate != default)
            Suggest(PaperField.Session, await db.AcademicSessions.Where(s => s.IsActive && s.StartDate <= form.ExamDate && s.EndDate >= form.ExamDate).Select(s => s.Name).FirstOrDefaultAsync(ct),
                "The session that contains the examination date");
        form = await CheckAsync();
        if (form.Examination is { Board: not null } examination)
        {
            Suggest(PaperField.Board, examination.Board, $"From examination {examination.Code}", 0.95m);
            Suggest(PaperField.Centres, PaperFormChecker.DescribeCentres(examination.Centres), $"From examination {examination.Code}", 0.95m);
        }
        foreach (var field in upload.Fields.Where(f => !f.IsConfirmed)) field.Value = PaperFormNames.Official(field.Field, field.Value, form);
    }

    private void Set(PaperUpload upload, PaperUploadField field, string? value, decimal? confidence, int? page, string? evidence, bool extracted = true)
    {
        if (extracted) field.ExtractedValue = value;
        if (field.IsConfirmed) return;
        if (field.Value != value)
            upload.Changes.Add(new PaperFieldChange { Field = field.Field, Type = PaperFieldChangeType.Extracted, OldValue = field.Value, NewValue = value, Confidence = confidence, OccurredAt = Now });
        (field.Value, field.Confidence, field.Page, field.Evidence) = (value, confidence, page, evidence is { Length: > 500 } ? evidence[..500] : evidence);
    }
}
