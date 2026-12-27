using System.Security.Cryptography;
using FluentValidation;
using GradeX.Application.Common;
using GradeX.Application.Features.Users;
using GradeX.Application.Security;
using GradeX.Domain.Auditing;
using GradeX.Domain.Scanning;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GradeX.Application.Features.Scanning;

/// <summary>A pile of answer pages and how far its sorting got.</summary>
public sealed record PileDto(int Id, string FileName, int PageCount, ScannedFileStatus Status, int Sorted, int Unmatched, string? Error, DateTime UploadedAt, string? UploadedBy);
/// <summary>A page of a pile that no answer book could be found for. Reason says why.</summary>
public sealed record UnmatchedPageDto(int Id, int PileId, string FileName, int Page, string? Barcode, string Reason, DateTime UploadedAt);
public sealed record AnswerPagesDto(IReadOnlyList<PileDto> Piles, IReadOnlyList<UnmatchedPageDto> Unmatched);

/// <summary>Step 1: every page of every file is the first page of one answer book, which it starts.</summary>
public sealed record UploadFirstPagesCommand(int BatchId, IReadOnlyList<UploadFileInput> Files) : IRequest<UploadResultDto>;
/// <summary>Step 2, one book: the pages are added to this answer book after the pages it already has, in the order given.</summary>
public sealed record AddAnswerPagesCommand(int AnswerBookId, IReadOnlyList<UploadFileInput> Files) : IRequest<UploadResultDto>;
/// <summary>Step 2, a pile: the answer pages of many books together. Each page joins the book its barcode names.</summary>
public sealed record UploadAnswerPilesCommand(int BatchId, IReadOnlyList<UploadFileInput> Files) : IRequest<UploadResultDto>;
public sealed record GetAnswerPagesQuery(int BatchId) : IRequest<AnswerPagesDto>;
public sealed record GetUnmatchedPageImageQuery(int Id) : IRequest<StoredImageDto>;
/// <summary>Tries the unmatched pages of a batch again, for example after more first pages were scanned. Returns how many found their book.</summary>
public sealed record SortAgainCommand(int BatchId) : IRequest<int>;
/// <summary>A person puts a page whose barcode could not be used into a book, after comparing it with the book.</summary>
public sealed record PlacePageCommand(int Id, int AnswerBookId, string Reason) : IRequest;
/// <summary>A person sets aside a page that belongs to no book of this batch.</summary>
public sealed record SetPageAsideCommand(int Id, string Reason) : IRequest;
/// <summary>Sorts the longest waiting pile. Sent by the background worker only, when no book is waiting to be processed.</summary>
public sealed record SortNextPileCommand : IRequest<bool>;

internal sealed class UploadFirstPagesValidator : AbstractValidator<UploadFirstPagesCommand>
{
    public UploadFirstPagesValidator() => RuleFor(c => c.Files).NotEmpty().WithMessage("Choose at least one file.").Must(f => f.Count <= UploadAnswerBooksValidator.MaximumFiles)
        .WithMessage($"Upload at most {UploadAnswerBooksValidator.MaximumFiles} files at a time.");
}
internal sealed class AddAnswerPagesValidator : AbstractValidator<AddAnswerPagesCommand>
{
    public AddAnswerPagesValidator() => RuleFor(c => c.Files).NotEmpty().WithMessage("Choose at least one file.").Must(f => f.Count <= UploadAnswerBooksValidator.MaximumFiles)
        .WithMessage($"Upload at most {UploadAnswerBooksValidator.MaximumFiles} files at a time.");
}
internal sealed class UploadAnswerPilesValidator : AbstractValidator<UploadAnswerPilesCommand>
{
    public UploadAnswerPilesValidator() => RuleFor(c => c.Files).NotEmpty().WithMessage("Choose at least one file.").Must(f => f.Count <= UploadAnswerBooksValidator.MaximumFiles)
        .WithMessage($"Upload at most {UploadAnswerBooksValidator.MaximumFiles} files at a time.");
}
internal sealed class PlacePageValidator : AbstractValidator<PlacePageCommand>
{
    public PlacePageValidator() => RuleFor(c => c.Reason).NotEmpty().WithMessage("Say how you know the page belongs to this book.").MaximumLength(500);
}
internal sealed class SetPageAsideValidator : AbstractValidator<SetPageAsideCommand>
{
    public SetPageAsideValidator() => RuleFor(c => c.Reason).NotEmpty().WithMessage("Say why the page is set aside.").MaximumLength(500);
}

/// <summary>Checks uploaded scans before anything is stored.</summary>
internal static class ScanUploads
{
    internal sealed record Checked(int Index, string Name, byte[] Content, DocumentInfo Info, string Hash);

    public static async Task<(UploadedFileDto[] Results, List<Checked> Accepted)> CheckAsync(IApplicationDbContext db, IReadOnlyList<UploadFileInput> files,
        Func<byte[], DocumentInfo> inspect, CancellationToken ct)
    {
        var results = new UploadedFileDto[files.Count];
        var accepted = new List<Checked>();
        for (var i = 0; i < files.Count; i++)
        {
            var file = files[i];
            var name = CleanName(file.FileName);
            string? error = null;
            DocumentInfo? info = null;
            string? hash = null;
            if (file.Size > UploadFileInput.MaximumBytes || file.Content.Length > UploadFileInput.MaximumBytes) error = "The file is larger than 50 MB.";
            else if (file.Content.Length == 0) error = "The file is empty.";
            else
            {
                try { info = inspect(file.Content); }
                catch (BusinessRuleException ex) { error = ex.Message; }
                hash = Convert.ToHexString(SHA256.HashData(file.Content));
                if (error is null && accepted.Any(a => a.Hash == hash)) error = "The same file is in this upload twice.";
                if (error is null && await db.ScannedFiles.Where(f => f.Sha256 == hash && f.Status != ScannedFileStatus.Removed)
                        .Select(f => new { f.FileName, Book = f.AnswerBook == null ? null : f.AnswerBook.Code }).FirstOrDefaultAsync(ct) is { } same)
                    error = same.Book is null ? $"This scan was already uploaded as {same.FileName}." : $"This scan was already uploaded as {same.FileName} (answer book {same.Book}).";
            }
            results[i] = new UploadedFileDto(name, file.Size ?? file.Content.LongLength, info?.PageCount ?? 0, null, null, error);
            if (error is null) accepted.Add(new Checked(i, name, file.Content, info!, hash!));
        }
        return (results, accepted);
    }

    public static string CleanName(string fileName)
    {
        var name = Path.GetFileName((fileName ?? "").Replace('\\', '/')).Trim();
        if (name.Length == 0) name = "answer-book";
        return name.Length > 200 ? name[^200..] : name;
    }

    /// <summary>Asks for the book to be read again, once. Values a person entered are kept.</summary>
    public static async Task QueueAsync(IApplicationDbContext db, AnswerBook book, int? requestedBy, DateTime now, string reason, CancellationToken ct)
    {
        if (!await db.ProcessingJobs.AnyAsync(j => j.AnswerBookId == book.Id && j.Status == JobStatus.Queued, ct))
            db.ProcessingJobs.Add(new ProcessingJob { AnswerBookId = book.Id, Status = JobStatus.Queued, RequestedAt = now, RequestedBy = requestedBy });
        (book.Status, book.StatusReason) = (AnswerBookStatus.Uploaded, reason);
    }

    /// <summary>The book a page barcode names: its serial starts the barcode. The longest serial wins when one serial starts another.</summary>
    public static (T Book, int? Page)? Match<T>(string? barcode, IEnumerable<T> books, Func<T, string> serial) where T : class
    {
        if (barcode is null) return null;
        return books.Select(b => (Book: b, Serial: serial(b), Read: PageBarcodes.Read(barcode, serial(b))))
            .Where(x => x.Read.Matches).OrderByDescending(x => x.Serial.Length).Select(x => ((T, int?)?)(x.Book, x.Read.Page)).FirstOrDefault();
    }
}

internal sealed class ScanStepHandlers(IApplicationDbContext db, IDocumentStorage storage, IDocumentInspector inspector, IAnswerBookReader reader, IScanProcessingQueue queue,
    AuditService audit, ICurrentUser currentUser, TimeProvider clock, ILogger<ScanStepHandlers> logger) :
    IRequestHandler<UploadFirstPagesCommand, UploadResultDto>, IRequestHandler<AddAnswerPagesCommand, UploadResultDto>, IRequestHandler<UploadAnswerPilesCommand, UploadResultDto>,
    IRequestHandler<GetAnswerPagesQuery, AnswerPagesDto>, IRequestHandler<GetUnmatchedPageImageQuery, StoredImageDto>, IRequestHandler<SortAgainCommand, int>,
    IRequestHandler<PlacePageCommand>, IRequestHandler<SetPageAsideCommand>, IRequestHandler<SortNextPileCommand, bool>
{
    private static readonly TimeSpan SortLimit = TimeSpan.FromMinutes(30);
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    private async Task<ScanningBatch> LoadOpenBatchAsync(int id, CancellationToken ct)
    {
        var batch = await db.ScanningBatches.FirstOrDefaultAsync(b => b.Id == id, ct) ?? throw new NotFoundException("Batch");
        if (batch.Status != BatchStatus.Open) throw new BusinessRuleException(batch.Status == BatchStatus.Draft ? "Open the batch before uploading." : "This batch is closed. Resume it to upload more.");
        return batch;
    }

    private static ScannedFile NewFile(ScanningBatch batch, ScanUploads.Checked file, string key, ScannedFileKind kind, int fromPage, int pages, int position) => new()
    {
        Batch = batch, Kind = kind, FromPage = fromPage, PageCount = pages, Position = position, FileName = file.Name, ContentType = file.Info.ContentType,
        SizeBytes = file.Content.LongLength, Sha256 = file.Hash, StorageKey = key, Status = ScannedFileStatus.Received
    };

    public async Task<UploadResultDto> Handle(UploadFirstPagesCommand c, CancellationToken ct)
    {
        var batch = await LoadOpenBatchAsync(c.BatchId, ct);
        var (checks, accepted) = await ScanUploads.CheckAsync(db, c.Files, reader.InspectPile, ct);
        var results = new List<UploadedFileDto>();
        foreach (var (check, index) in checks.Select((x, i) => (x, i)))
        {
            if (check.Error is not null) { results.Add(check); continue; }
            var file = accepted.First(a => a.Index == index);
            string? key = null;
            try
            {
                key = await storage.SaveAsync(file.Content, ct);
                var books = new List<AnswerBook>();
                for (var page = 1; page <= file.Info.PageCount; page++)
                {
                    var book = new AnswerBook
                    {
                        Code = $"NEW-{Guid.NewGuid():N}"[..30], BatchId = batch.Id, ExaminationId = batch.ExaminationId, PaperId = batch.PaperId, Status = AnswerBookStatus.Uploaded,
                        StatusReason = "Waiting for its first page to be read.", PageCount = 0
                    };
                    book.Files.Add(NewFile(batch, file, key, ScannedFileKind.FirstPage, page, 1, 1));
                    books.Add(book);
                }
                db.AnswerBooks.AddRange(books);
                await db.InTransactionAsync(async () =>
                {
                    await db.SaveChangesAsync(ct);
                    foreach (var book in books)
                    {
                        book.Code = $"AB-{Now.Year}-{book.Id:000000}";
                        db.ProcessingJobs.Add(new ProcessingJob { AnswerBookId = book.Id, Status = JobStatus.Queued, RequestedAt = Now, RequestedBy = currentUser.UserId });
                        audit.AddFor(book, AuditActions.AnswerBookUploaded, $"Scanned the first page of answer book {book.Code} into batch {batch.BatchNumber} (step 1).",
                            new { file = file.Name, page = book.Files.First().FromPage, file.Hash });
                    }
                    await db.SaveChangesAsync(ct);
                }, ct);
                results.AddRange(books.Select(b => check with
                {
                    FileName = books.Count == 1 ? check.FileName : $"{check.FileName}, page {b.Files.First().FromPage}", PageCount = 1, AnswerBookId = b.Id, AnswerBookCode = b.Code
                }));
            }
            catch (Exception ex) when (ex is DbUpdateException or BusinessRuleException)
            {
                if (key is not null) storage.Delete(key);
                db.ClearChanges();
                batch = await db.ScanningBatches.FirstAsync(b => b.Id == c.BatchId, ct);
                results.Add(check with { Error = "This file could not be saved. It may have been uploaded at the same moment by someone else." });
            }
        }
        queue.Notify();
        return new UploadResultDto(results.Count(r => r.Error is null), results.Count(r => r.Error is not null), results);
    }

    public async Task<UploadResultDto> Handle(AddAnswerPagesCommand c, CancellationToken ct)
    {
        var book = await db.AnswerBooks.Include(b => b.Files).FirstOrDefaultAsync(b => b.Id == c.AnswerBookId, ct) ?? throw new NotFoundException("Answer book");
        if (book.IsBusy) throw new BusinessRuleException("This answer book is being processed. Wait a moment.");
        if (book.IsFinal) throw new BusinessRuleException(book.Status == AnswerBookStatus.Rejected ? "This answer book was rejected." : "This answer book is approved, so pages can no longer be added.");
        var batch = await LoadOpenBatchAsync(book.BatchId, ct);
        var (results, accepted) = await ScanUploads.CheckAsync(db, c.Files, reader.Inspect, ct);
        var live = book.Files.Where(f => f.Status != ScannedFileStatus.Removed).ToList();
        var total = live.Sum(f => f.PageCount) + accepted.Sum(a => a.Info.PageCount);
        if (accepted.Count > 0 && total > reader.MaximumPages)
            foreach (var a in accepted.ToList())
            {
                results[a.Index] = results[a.Index] with { Error = $"The book would have {total} pages; an answer book may have at most {reader.MaximumPages}." };
                accepted.Remove(a);
            }
        if (accepted.Count == 0) return new UploadResultDto(0, results.Length, results);

        var keys = new List<string>();
        try
        {
            var position = live.Select(f => f.Position).DefaultIfEmpty().Max();
            foreach (var file in accepted)
            {
                var key = await storage.SaveAsync(file.Content, ct);
                keys.Add(key);
                book.Files.Add(NewFile(batch, file, key, ScannedFileKind.AnswerPages, 1, file.Info.PageCount, ++position));
            }
            var pages = accepted.Sum(a => a.Info.PageCount);
            await ScanUploads.QueueAsync(db, book, currentUser.RequireUserId(), Now, $"{pages} answer pages added. Waiting to be processed.", ct);
            audit.AddFor(book, AuditActions.AnswerPagesAdded, $"Scanned {pages} answer pages into answer book {book.Code} (step 2).",
                new { files = accepted.Select(a => new { a.Name, a.Hash, a.Info.PageCount }) });
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            foreach (var key in keys) storage.Delete(key);
            throw new ConflictException("These pages could not be saved. They may have been uploaded at the same moment by someone else.");
        }
        foreach (var a in accepted) results[a.Index] = results[a.Index] with { AnswerBookId = book.Id, AnswerBookCode = book.Code };
        queue.Notify();
        return new UploadResultDto(accepted.Count, results.Length - accepted.Count, results);
    }

    public async Task<UploadResultDto> Handle(UploadAnswerPilesCommand c, CancellationToken ct)
    {
        var batch = await LoadOpenBatchAsync(c.BatchId, ct);
        var (results, accepted) = await ScanUploads.CheckAsync(db, c.Files, reader.InspectPile, ct);
        foreach (var file in accepted)
        {
            string? key = null;
            try
            {
                key = await storage.SaveAsync(file.Content, ct);
                var pile = NewFile(batch, file, key, ScannedFileKind.Pile, 1, file.Info.PageCount, 0);
                pile.Status = ScannedFileStatus.Sorting;
                db.ScannedFiles.Add(pile);
                await db.SaveNewAsync(audit, pile, AuditActions.AnswerPilesUploaded,
                    $"Uploaded {file.Info.PageCount} answer pages ({file.Name}) to batch {batch.BatchNumber}, to be sorted into their books (step 2).", new { file.Name, file.Hash }, ct);
            }
            catch (DbUpdateException)
            {
                if (key is not null) storage.Delete(key);
                db.ClearChanges();
                batch = await db.ScanningBatches.FirstAsync(b => b.Id == c.BatchId, ct);
                results[file.Index] = results[file.Index] with { Error = "This file could not be saved. It may have been uploaded at the same moment by someone else." };
            }
        }
        queue.Notify();
        return new UploadResultDto(results.Count(r => r.Error is null), results.Count(r => r.Error is not null), results);
    }

    public async Task<AnswerPagesDto> Handle(GetAnswerPagesQuery q, CancellationToken ct)
    {
        if (!await db.ScanningBatches.AnyAsync(b => b.Id == q.BatchId, ct)) throw new NotFoundException("Batch");
        var piles = await db.ScannedFiles.AsNoTracking().Where(f => f.BatchId == q.BatchId && f.Kind == ScannedFileKind.Pile && f.Status != ScannedFileStatus.Removed)
            .OrderByDescending(f => f.Id)
            .Select(f => new
            {
                f.Id, f.FileName, f.PageCount, f.Status, f.Error, f.CreatedAt, UploadedBy = db.Users.Where(u => u.Id == f.CreatedBy).Select(u => u.FullName).FirstOrDefault(),
                Sorted = db.ScannedFiles.Count(x => x.SourceFileId == f.Id && x.AnswerBookId != null),
                Unmatched = db.ScannedFiles.Count(x => x.SourceFileId == f.Id && x.Status == ScannedFileStatus.Unmatched)
            }).ToListAsync(ct);
        var unmatched = await db.ScannedFiles.AsNoTracking().Where(f => f.BatchId == q.BatchId && f.Status == ScannedFileStatus.Unmatched)
            .OrderBy(f => f.SourceFileId).ThenBy(f => f.FromPage)
            .Select(f => new UnmatchedPageDto(f.Id, f.SourceFileId ?? 0, f.FileName, f.FromPage, f.PageBarcode, f.Error ?? "", f.CreatedAt)).ToListAsync(ct);
        return new AnswerPagesDto([.. piles.Select(p => new PileDto(p.Id, p.FileName, p.PageCount, p.Status, p.Sorted, p.Unmatched, p.Error, p.CreatedAt, p.UploadedBy))], unmatched);
    }

    public async Task<StoredImageDto> Handle(GetUnmatchedPageImageQuery q, CancellationToken ct)
    {
        var file = await db.ScannedFiles.AsNoTracking().FirstOrDefaultAsync(f => f.Id == q.Id && f.Kind == ScannedFileKind.AnswerPages && f.SourceFileId != null, ct)
            ?? throw new NotFoundException("Page");
        return new StoredImageDto(inspector.RenderPage(await storage.ReadAsync(file.StorageKey, ct), file.ContentType, file.FromPage), "image/png");
    }

    public async Task<int> Handle(SortAgainCommand c, CancellationToken ct)
    {
        await LoadOpenBatchAsync(c.BatchId, ct);
        // A pile that could not be read is read again by the worker.
        foreach (var pile in await db.ScannedFiles.Where(f => f.BatchId == c.BatchId && f.Kind == ScannedFileKind.Pile && f.Status == ScannedFileStatus.Failed).ToListAsync(ct))
            (pile.Status, pile.Error) = (ScannedFileStatus.Sorting, null);
        var pages = await db.ScannedFiles.Include(f => f.SourceFile).Where(f => f.BatchId == c.BatchId && f.Status == ScannedFileStatus.Unmatched && f.PageBarcode != null).ToListAsync(ct);
        var placed = await PlaceAsync(c.BatchId, pages, ct);
        audit.Add(AuditActions.AnswerPilesSorted, $"Sorted the unmatched answer pages of batch {c.BatchId} again: {placed} of {pages.Count} found their book.",
            entityType: nameof(ScanningBatch), entityId: c.BatchId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        await db.SaveChangesAsync(ct);
        queue.Notify();
        return placed;
    }

    public async Task Handle(PlacePageCommand c, CancellationToken ct)
    {
        var page = await db.ScannedFiles.FirstOrDefaultAsync(f => f.Id == c.Id && f.Status == ScannedFileStatus.Unmatched, ct) ?? throw new NotFoundException("Unmatched page");
        await LoadOpenBatchAsync(page.BatchId, ct);
        var book = await db.AnswerBooks.Include(b => b.Files).FirstOrDefaultAsync(b => b.Id == c.AnswerBookId && b.BatchId == page.BatchId, ct)
            ?? throw new BusinessRuleException("Choose an answer book of this batch.");
        if (book.IsFinal) throw new BusinessRuleException($"Answer book {book.Code} is already decided, so pages can no longer be added.");
        if (book.IsBusy) throw new BusinessRuleException($"Answer book {book.Code} is being processed. Wait a moment.");
        if (book.Files.Where(f => f.Status != ScannedFileStatus.Removed).Sum(f => f.PageCount) + 1 > reader.MaximumPages)
            throw new BusinessRuleException($"Answer book {book.Code} already has {reader.MaximumPages} pages.");
        (page.AnswerBookId, page.Status, page.Error) = (book.Id, ScannedFileStatus.Received, null);
        page.Position = book.Files.Select(f => f.Position).DefaultIfEmpty().Max() + 1;
        await ScanUploads.QueueAsync(db, book, currentUser.RequireUserId(), Now, "An answer page was added by hand. Waiting to be processed.", ct);
        audit.AddFor(book, AuditActions.AnswerPagePlaced, $"Put page {page.FromPage} of {page.FileName} into answer book {book.Code} by hand.",
            new { page = page.FromPage, page.FileName, page.PageBarcode, reason = c.Reason.Trim() });
        await db.SaveChangesAsync(ct);
        queue.Notify();
    }

    public async Task Handle(SetPageAsideCommand c, CancellationToken ct)
    {
        var page = await db.ScannedFiles.FirstOrDefaultAsync(f => f.Id == c.Id && f.Status == ScannedFileStatus.Unmatched, ct) ?? throw new NotFoundException("Unmatched page");
        var note = $"Set aside: {c.Reason.Trim()}";
        (page.Status, page.Error) = (ScannedFileStatus.Removed, note.Length > 500 ? note[..500] : note);
        audit.AddFor(page, AuditActions.AnswerPageSetAside, $"Set aside page {page.FromPage} of {page.FileName}: it belongs to no answer book of this batch.",
            new { page = page.FromPage, page.PageBarcode, reason = c.Reason.Trim() });
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> Handle(SortNextPileCommand request, CancellationToken ct)
    {
        var pile = await db.ScannedFiles.Include(f => f.Batch).Where(f => f.Kind == ScannedFileKind.Pile && f.Status == ScannedFileStatus.Sorting).OrderBy(f => f.Id).FirstOrDefaultAsync(ct);
        if (pile is null) return false;
        try
        {
            using var limited = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limited.CancelAfter(SortLimit);
            var content = await storage.ReadAsync(pile.StorageKey, ct);
            var barcodes = await reader.ReadPageBarcodesAsync([.. Enumerable.Range(pile.FromPage, pile.PageCount).Select(p => new ScanPageSource(content, pile.ContentType, p))], limited.Token);
            var pages = barcodes.Select((barcode, i) => new ScannedFile
            {
                BatchId = pile.BatchId, Kind = ScannedFileKind.AnswerPages, SourceFile = pile, FromPage = pile.FromPage + i, PageCount = 1, FileName = pile.FileName,
                ContentType = pile.ContentType, SizeBytes = pile.SizeBytes, Sha256 = pile.Sha256, StorageKey = pile.StorageKey, PageBarcode = barcode is { Length: > 60 } ? barcode[..60] : barcode,
                Status = ScannedFileStatus.Unmatched, Error = "No barcode could be read on this page."
            }).ToList();
            db.ScannedFiles.AddRange(pages);
            var placed = await PlaceAsync(pile.BatchId, pages, ct);
            (pile.Status, pile.Error) = (ScannedFileStatus.Sorted, null);
            audit.AddFor(pile, AuditActions.AnswerPilesSorted, $"Sorted {pile.FileName}: {placed} of {pages.Count} pages found their answer book.",
                new { placed, unmatched = pages.Count - placed });
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Sorting pile {FileId} failed", pile.Id);
            db.ClearChanges();
            var failed = await db.ScannedFiles.FirstAsync(f => f.Id == pile.Id, ct);
            (failed.Status, failed.Error) = (ScannedFileStatus.Failed, ex is OperationCanceledException
                ? "Sorting took too long. Upload the pages in smaller files." : "The pages could not be read. Try again with Sort again, or scan them again.");
            audit.AddFor(failed, AuditActions.AnswerPilesSorted, $"Could not sort {failed.FileName}.", new { error = failed.Error });
            await db.SaveChangesAsync(ct);
        }
        return true;
    }

    /// <summary>
    /// Puts each page into the book of this batch its barcode names, after the pages that book already has and in page-number order.
    /// A page that cannot be placed stays unmatched with the reason. Returns how many were placed.
    /// </summary>
    private async Task<int> PlaceAsync(int batchId, List<ScannedFile> pages, CancellationToken ct)
    {
        var books = await db.AnswerBooks.Include(b => b.Files).Where(b => b.BatchId == batchId && b.BarcodeSerial != null && b.Status != AnswerBookStatus.Rejected).ToListAsync(ct);
        var placed = new List<(ScannedFile Page, AnswerBook Book, int? Number)>();
        foreach (var page in pages)
        {
            if (page.PageBarcode is null) continue;
            if (ScanUploads.Match(page.PageBarcode, books, b => b.BarcodeSerial!) is not { } match)
                page.Error = $"No answer book of this batch has the serial number in barcode {page.PageBarcode}. Scan its first page (step 1), then sort again.";
            else if (match.Book.IsFinal)
                page.Error = $"Answer book {match.Book.Code} is already decided, so pages can no longer be added to it.";
            else if (match.Book.Files.Where(f => f.Status != ScannedFileStatus.Removed).Sum(f => f.PageCount) + placed.Count(p => p.Book == match.Book) + 1 > reader.MaximumPages)
                page.Error = $"Answer book {match.Book.Code} already has {reader.MaximumPages} pages.";
            else placed.Add((page, match.Book, match.Page));
        }
        foreach (var group in placed.GroupBy(p => p.Book))
        {
            var book = group.Key;
            var position = book.Files.Select(f => f.Position).DefaultIfEmpty().Max();
            foreach (var (page, _, number) in group.OrderBy(p => p.Number ?? int.MaxValue).ThenBy(p => p.Page.FromPage))
            {
                (page.AnswerBook, page.AnswerBookId, page.PageNumber, page.Status, page.Error, page.Position) = (book, book.Id, number, ScannedFileStatus.Received, null, ++position);
                page.SourceFile ??= await db.ScannedFiles.FirstAsync(f => f.Id == page.SourceFileId, ct);
            }
            await ScanUploads.QueueAsync(db, book, group.First().Page.SourceFile!.CreatedBy, Now, $"{group.Count()} answer pages sorted into this book. Waiting to be processed.", ct);
            audit.AddFor(book, AuditActions.AnswerPagesAdded, $"Sorted {group.Count()} answer pages into answer book {book.Code} by their barcodes (step 2).",
                new { pages = group.Select(p => new { p.Page.FileName, page = p.Page.FromPage, p.Number }) });
        }
        return placed.Count;
    }
}
