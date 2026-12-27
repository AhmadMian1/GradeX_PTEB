using GradeX.Application.Common;
using GradeX.Application.Security;
using GradeX.Domain.Auditing;
using GradeX.Domain.Scanning;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GradeX.Application.Features.Scanning;

/// <summary>Processes the longest waiting answer book. Returns false when nothing is waiting. Sent by the background worker only.</summary>
public sealed record ProcessNextAnswerBookCommand : IRequest<bool>;
/// <summary>Puts books back in the queue whose processing was cut off by a restart.</summary>
public sealed record RequeueInterruptedAnswerBooksCommand : IRequest;

/// <summary>
/// Reads the barcode, the cover and every page of a scanned book, then runs the record checks. The original files are
/// only read; page images, thumbnails and crops are stored beside them, encrypted.
/// </summary>
internal sealed class ProcessAnswerBookHandlers(IApplicationDbContext db, IDocumentStorage storage, IAnswerBookReader reader, BookletVerifier verifier,
    AuditService audit, TimeProvider clock, ILogger<ProcessAnswerBookHandlers> logger, ISender sender) :
    IRequestHandler<ProcessNextAnswerBookCommand, bool>, IRequestHandler<RequeueInterruptedAnswerBooksCommand>
{
    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(10);
    private const int MaximumAttempts = 3;
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task Handle(RequeueInterruptedAnswerBooksCommand request, CancellationToken ct)
    {
        foreach (var job in await db.ProcessingJobs.Include(j => j.AnswerBook).Where(j => j.Status == JobStatus.Running).ToListAsync(ct))
            (job.Status, job.AnswerBook.Status) = job.Attempts >= MaximumAttempts ? (JobStatus.Failed, job.AnswerBook.Status) : (JobStatus.Queued, AnswerBookStatus.Uploaded);
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> Handle(ProcessNextAnswerBookCommand request, CancellationToken ct)
    {
        var job = await db.ProcessingJobs.Where(j => j.Status == JobStatus.Queued).OrderBy(j => j.Id).FirstOrDefaultAsync(ct);
        // Piles are sorted only when no book is waiting, so every first page already has its serial number.
        if (job is null) return await sender.Send(new SortNextPileCommand(), ct);
        var book = await verifier.LoadAsync(job.AnswerBookId, ct);
        await db.PageAnomalies.Where(a => a.AnswerBookId == book.Id).LoadAsync(ct);
        (job.Status, job.StartedAt, job.Attempts, book.Status, book.StatusReason) = (JobStatus.Running, Now, job.Attempts + 1, AnswerBookStatus.Processing, "Reading the barcode, cover and pages.");
        foreach (var file in book.Files) file.Status = ScannedFileStatus.Processing;
        await db.SaveChangesAsync(ct);

        var newKeys = new List<string>();
        try
        {
            using var limited = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limited.CancelAfter(Limit);
            var files = book.Files.Where(f => f.Status != ScannedFileStatus.Removed).OrderBy(f => f.Position).ToList();
            var sources = new List<(ScannedFile File, ScanPageSource Source)>();
            foreach (var file in files)
            {
                var content = await storage.ReadAsync(file.StorageKey, ct);
                for (var page = file.FromPage; page < file.FromPage + file.PageCount; page++) sources.Add((file, new ScanPageSource(content, file.ContentType, page)));
            }
            if (sources.Count == 0) throw new BusinessRuleException("This answer book has no pages.");
            // A first page scanned on its own in step 1 is the cover, whatever it looks like.
            var cover = sources.FindIndex(s => s.File.Kind == ScannedFileKind.FirstPage);
            var reading = await reader.ReadAsync([.. sources.Select(s => s.Source)], limited.Token, cover >= 0 ? cover + 1 : null);

            async Task<string?> Store(byte[]? image)
            {
                if (image is null) return null;
                var key = await storage.SaveAsync(image, ct);
                newKeys.Add(key);
                return key;
            }

            await db.InTransactionAsync(async () =>
            {
                await SavePagesAsync(book, reading, sources.Select(s => s.File).ToList(), Store);
                await db.SaveChangesAsync(ct);
                await SaveBarcodeAsync(book, reading.Barcode, Store, ct);
                await SaveCoverAsync(book, reading, Store);
                (book.ProcessedAt, job.Engine) = (Now, reading.Engine);
                foreach (var file in files) (file.Status, file.Error) = (ScannedFileStatus.Processed, null);
                var record = await verifier.VerifyAsync(book, null, ct);
                (job.Status, job.CompletedAt, job.Error) = (JobStatus.Completed, Now, null);
                audit.AddFor(book, AuditActions.AnswerBookProcessed, $"Read answer book {book.Code}: {book.PageCount} pages, {book.WrittenPages} written, {book.BlankPages} blank.",
                    new { reading.Engine, barcode = book.BarcodeSerial, barcodeValidation = book.BarcodeValidation?.ToString(), outcome = record.Outcome.ToString(), status = book.Status.ToString() });
                await db.SaveChangesAsync(ct);
            }, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Processing answer book {AnswerBookId} failed", book.Id);
            foreach (var key in newKeys) storage.Delete(key);
            db.ClearChanges();
            var message = ex switch
            {
                BusinessRuleException => ex.Message,
                OperationCanceledException => "Processing took too long. Scan the book again at a lower resolution, or try again.",
                _ => "This scan could not be processed. Try again, or scan the book again."
            };
            await FailAsync(job.Id, message, ct);
        }
        return true;
    }

    private async Task FailAsync(int jobId, string message, CancellationToken ct)
    {
        var job = await db.ProcessingJobs.FirstAsync(j => j.Id == jobId, ct);
        var book = await verifier.LoadAsync(job.AnswerBookId, ct);
        (job.Status, job.Error, job.CompletedAt) = (JobStatus.Failed, message, Now);
        foreach (var file in book.Files.Where(f => f.Status == ScannedFileStatus.Processing)) (file.Status, file.Error) = (ScannedFileStatus.Failed, message);
        if (!book.Exceptions.Any(e => e.Type == ExceptionType.ProcessingFailed && e.Status == ExceptionStatus.Open))
            book.Exceptions.Add(new BookletException
            {
                Type = ExceptionType.ProcessingFailed, Severity = ExceptionSeverity.Critical, Status = ExceptionStatus.Open, Description = message, RaisedAt = Now
            });
        (book.Status, book.StatusReason) = (AnswerBookStatus.Exception, message);
        audit.AddFor(book, AuditActions.AnswerBookProcessingFailed, $"Could not process answer book {book.Code}.", new { message });
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Pages a person has already reviewed keep their classification; the rest take what the analysis found.</summary>
    private async Task SavePagesAsync(AnswerBook book, AnswerBookReading reading, List<ScannedFile> files, Func<byte[]?, Task<string?>> store)
    {
        var filePages = new Dictionary<int, int>();
        var changes = new List<(AnswerBookPage Page, PageClassification? Old, PageClassification New, decimal Confidence)>();
        foreach (var read in reading.Pages)
        {
            var file = files[read.Sequence - 1];
            var filePage = filePages[file.Id] = filePages.GetValueOrDefault(file.Id, file.FromPage - 1) + 1;
            var page = book.Pages.FirstOrDefault(p => p.ScanSequence == read.Sequence);
            if (page is null)
            {
                page = new AnswerBookPage { ScanSequence = read.Sequence, Fingerprint = read.Fingerprint, ScannedFileId = file.Id, FilePage = filePage };
                book.Pages.Add(page);
            }
            var old = page.ThumbnailKey;
            (page.ScannedFileId, page.FilePage, page.IsCover, page.DetectedContent, page.Confidence) = (file.Id, filePage, read.LooksLikeCover, read.Content, (decimal)read.Confidence);
            (page.InkCoverage, page.Sharpness, page.Contrast, page.Readability) = ((decimal)read.InkCoverage, (decimal)Math.Min(read.Sharpness, 99_999_999), (decimal)read.Contrast, read.Readability);
            (page.RotationDegrees, page.IsDamaged, page.Fingerprint, page.Note) = (read.RotationDegrees, read.IsDamaged, read.Fingerprint, read.Note is { Length: > 500 } n ? n[..500] : read.Note);
            page.BarcodeValue = read.LooksLikeCover ? null : Clip(read.Barcode, 60);
            page.ThumbnailKey = await store(read.Thumbnail);
            if (old is not null) storage.Delete(old);
            if (page.IsReviewed) continue;
            var classification = PageRules.Classify(read);
            if (page.Id == 0 || page.Classification != classification)
                changes.Add((page, page.Id == 0 ? null : page.Classification, classification, (decimal)read.Confidence));
            page.Classification = classification;
        }
        await db.SaveChangesAsync(CancellationToken.None);
        foreach (var (page, old, classification, confidence) in changes)
            db.PageClassifications.Add(new PageClassificationChange
            {
                PageId = page.Id, AnswerBookId = book.Id, OldClassification = old, NewClassification = classification,
                Source = ClassificationSource.System, Confidence = confidence, OccurredAt = Now
            });

        // Duplicates point at the page they repeat, and every unusual page is recorded as an anomaly.
        foreach (var read in reading.Pages)
        {
            var page = book.Pages.First(p => p.ScanSequence == read.Sequence);
            page.DuplicateOfPageId = read.DuplicateOfSequence is { } of ? book.Pages.First(p => p.ScanSequence == of).Id : null;
            foreach (var (type, description) in Anomalies(read))
                if (!book.Anomalies.Any(a => a.PageId == page.Id && a.Type == type && a.Status == AnomalyStatus.Open))
                    book.Anomalies.Add(new PageAnomaly { PageId = page.Id, Type = type, Status = AnomalyStatus.Open, Description = description, DetectedAt = Now });
        }
        if (reading.CoverSequence != 1 && !book.Anomalies.Any(a => a.Type == AnomalyType.UncertainOrder && a.Status == AnomalyStatus.Open))
            book.Anomalies.Add(new PageAnomaly
            {
                Type = AnomalyType.UncertainOrder, Status = AnomalyStatus.Open, DetectedAt = Now,
                Description = reading.CoverSequence is { } cover ? $"The cover was found on page {cover}, not page 1." : "No page looks like the cover."
            });
    }

    private static IEnumerable<(AnomalyType, string)> Anomalies(PageReading read)
    {
        if (read.DuplicateOfSequence is { } of) yield return (AnomalyType.SuspectedDuplicate, $"Looks identical to page {of}.");
        if (read.IsDamaged) yield return (AnomalyType.Damaged, read.Note ?? "The page looks damaged.");
        if (read.Content != PageContent.Blank && read.Readability == Readability.Unreadable) yield return (AnomalyType.Unreadable, "The writing is too faint or blurred to read.");
        else if (read.Content != PageContent.Blank && read.Readability == Readability.Poor) yield return (AnomalyType.PoorQuality, "The writing is faint or blurred.");
        if (read.RotationDegrees != 0) yield return (AnomalyType.Rotated, read.RotationDegrees == 180 ? "The page is upside down." : "The page is scanned sideways.");
        if (read.Content == PageContent.Uncertain) yield return (AnomalyType.UncertainContent, "Only a few marks were found: it may be blank or written.");
    }

    /// <summary>A barcode a person typed is kept; what was scanned is still recorded beside it.</summary>
    private async Task SaveBarcodeAsync(AnswerBook book, BarcodeReading read, Func<byte[]?, Task<string?>> store, CancellationToken ct)
    {
        var manual = await db.AnswerBookBarcodes.AnyAsync(b => b.AnswerBookId == book.Id && b.Source == BarcodeSource.Manual, ct);
        var serial = BookletVerifier.NormalizeSerial(read.Value);
        var validation = manual ? BarcodeValidation.Unreadable : await verifier.ValidateBarcodeAsync(book, serial, ct);
        if (manual && serial is not null)
        {
            // Validated without changing the book's own barcode.
            var current = (book.BarcodeSerial, book.BarcodeInventoryId, book.BarcodeValidation);
            validation = await verifier.ValidateBarcodeAsync(book, serial, ct);
            (book.BarcodeSerial, book.BarcodeInventoryId, book.BarcodeValidation) = current;
        }
        book.Barcodes.Add(new AnswerBookBarcode
        {
            Serial = serial, Source = BarcodeSource.Scanned, Confidence = Math.Round((decimal)read.Confidence, 3), Format = read.Format, PageSequence = read.PageSequence,
            ImageKey = await store(read.Image), Evidence = read.Evidence is { Length: > 500 } e ? e[..500] : read.Evidence, Validation = serial is null ? BarcodeValidation.Unreadable : validation,
            RecordedAt = Now
        });
    }

    /// <summary>Values a person corrected or confirmed stay; what was read is stored beside them.</summary>
    private async Task SaveCoverAsync(AnswerBook book, AnswerBookReading reading, Func<byte[]?, Task<string?>> store)
    {
        book.CoverExtractions.Add(new CoverExtraction
        {
            Engine = reading.Engine, CoverPageSequence = reading.CoverSequence, ExtractedAt = Now,
            MeanConfidence = reading.Cover.Count == 0 ? null : Math.Round((decimal)reading.Cover.Average(c => c.Confidence), 3)
        });
        foreach (var name in Enum.GetValues<CoverField>())
        {
            var read = reading.Cover.FirstOrDefault(c => c.Field == name);
            var field = book.CoverFields.FirstOrDefault(f => f.Field == name);
            if (field is null) book.CoverFields.Add(field = new CoverFieldValue { Field = name });
            var value = name == CoverField.BarcodeSerial ? BookletVerifier.NormalizeSerial(read?.Value) : Clip(read?.Value);
            var old = field.ImageKey;
            (field.ExtractedValue, field.ImageKey) = (value, await store(read?.Image));
            if (old is not null) storage.Delete(old);
            if (field.IsConfirmed) continue;
            if (field.Value != value)
                book.CoverCorrections.Add(new CoverFieldCorrection
                {
                    Field = name, Type = CoverFieldChangeType.Extracted, OldValue = field.Value, NewValue = value,
                    OriginalConfidence = read is null ? null : Math.Round((decimal)read.Confidence, 3), OccurredAt = Now
                });
            (field.Value, field.Confidence, field.Evidence) = (value, read is null ? null : Math.Round((decimal)read.Confidence, 3), Clip(read?.Evidence, 500));
        }
    }

    private static string? Clip(string? value, int max = 300) => value is null ? null : value.Length > max ? value[..max] : value;
}

/// <summary>How a page reading becomes a classification.</summary>
public static class PageRules
{
    /// <summary>The most serious finding decides the classification; everything found is also kept as an anomaly.</summary>
    public static PageClassification Classify(PageReading read) => true switch
    {
        _ when read.DuplicateOfSequence is not null => PageClassification.SuspectedDuplicate,
        _ when read.IsDamaged => PageClassification.Damaged,
        _ when read.Content != PageContent.Blank && read.Readability == Readability.Unreadable => PageClassification.Unreadable,
        _ when read.RotationDegrees != 0 && !read.LooksLikeCover => PageClassification.Rotated,
        _ when read.Content == PageContent.Uncertain => PageClassification.Uncertain,
        _ when read.Content == PageContent.Blank => PageClassification.Blank,
        _ => PageClassification.Written
    };

}
