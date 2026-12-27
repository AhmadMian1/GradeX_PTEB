using GradeX.API.Security;
using GradeX.Application.Common;
using GradeX.Application.Features.Scanning;
using GradeX.Domain.Identity;
using GradeX.Domain.Scanning;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace GradeX.API.Controllers;

/// <summary>
/// Scanning batches, uploads and the barcode inventory. A barcode only identifies the physical answer book; the candidate
/// is found by the roll number on the cover. Scans are read on this server and never sent elsewhere.
/// </summary>
[ApiController, Route("api/scanning"), Produces("application/json")]
public sealed class ScanningController(ISender mediator) : ControllerBase
{
    private const long MaximumUpload = 300L * 1024 * 1024;

    public sealed record BatchRequest(int ExaminationId, int PaperId, int? TechnologyId, string? Centre, DateOnly ScanDate, string? Description);
    public sealed record UpdateBatchRequest(int PaperId, int? TechnologyId, string? Centre, DateOnly ScanDate, string? Description, byte[] RowVersion);
    public sealed record RangeRequest(int ExaminationId, string? Prefix, long First, long Last, int Width, string? Centre);
    public sealed record ReasonRequest(string Reason);

    /// <summary>Scanning figures and recent activity, filtered by examination, batch and upload dates.</summary>
    [HttpGet("dashboard"), HasPermission(Permissions.ScanningView)]
    public Task<ScanningDashboardDto> Dashboard([FromQuery] GetScanningDashboardQuery query, CancellationToken ct) => mediator.Send(query, ct);

    [HttpGet("batches"), HasPermission(Permissions.ScanningView)]
    public Task<PagedResult<BatchListItemDto>> Batches([FromQuery] GetBatchesQuery query, CancellationToken ct) => mediator.Send(query, ct);

    /// <summary>Active examinations and their papers with an approved version, for the batch form.</summary>
    [HttpGet("batches/options"), HasPermission(Permissions.ScanningView)]
    public Task<IReadOnlyList<ScanExaminationOptionDto>> BatchOptions(CancellationToken ct) => mediator.Send(new GetBatchOptionsQuery(), ct);

    [HttpGet("batches/{id:int}"), HasPermission(Permissions.ScanningView)]
    public Task<BatchDto> Batch(int id, CancellationToken ct) => mediator.Send(new GetBatchQuery(id), ct);

    /// <summary>Creates a draft batch for a paper of an active examination. The signed-in user is its operator.</summary>
    [HttpPost("batches"), HasPermission(Permissions.ScanningManage)]
    public async Task<IdResponse> CreateBatch(BatchRequest r, CancellationToken ct) =>
        new(await mediator.Send(new CreateBatchCommand(r.ExaminationId, r.PaperId, r.TechnologyId, r.Centre, r.ScanDate, r.Description), ct));

    /// <summary>Changes a draft batch.</summary>
    [HttpPut("batches/{id:int}"), HasPermission(Permissions.ScanningManage)]
    public async Task<IActionResult> UpdateBatch(int id, UpdateBatchRequest r, CancellationToken ct)
    {
        await mediator.Send(new UpdateBatchCommand(id, r.PaperId, r.TechnologyId, r.Centre, r.ScanDate, r.Description, r.RowVersion), ct);
        return NoContent();
    }

    /// <summary>Opens a draft batch, or resumes a closed one.</summary>
    [HttpPost("batches/{id:int}/open"), HasPermission(Permissions.ScanningManage)]
    public async Task<IActionResult> OpenBatch(int id, CancellationToken ct)
    {
        await mediator.Send(new SetBatchStatusCommand(id, BatchStatus.Open), ct);
        return NoContent();
    }

    [HttpPost("batches/{id:int}/close"), HasPermission(Permissions.ScanningManage)]
    public async Task<IActionResult> CloseBatch(int id, CancellationToken ct)
    {
        await mediator.Send(new SetBatchStatusCommand(id, BatchStatus.Closed), ct);
        return NoContent();
    }

    /// <summary>
    /// Uploads PDF, JPG or PNG scans of up to 50 MB each. Each PDF is one answer book; with combineImages the images are
    /// the pages of one book, in the order sent. Each file gets its own result: a file already uploaded is refused.
    /// </summary>
    [HttpPost("batches/{id:int}/files"), HasPermission(Permissions.ScanningManage), RequestSizeLimit(MaximumUpload), RequestFormLimits(MultipartBodyLengthLimit = MaximumUpload)]
    public async Task<UploadResultDto> Upload(int id, [FromForm] List<IFormFile> files, [FromForm] bool combineImages, CancellationToken ct) =>
        await mediator.Send(new UploadAnswerBooksCommand(id, await ReadAsync(files, ct), combineImages), ct);

    /// <summary>Step 1: scanned first pages. Every page of every file starts one answer book, whose barcode and cover are then read.</summary>
    [HttpPost("batches/{id:int}/first-pages"), HasPermission(Permissions.ScanningManage), RequestSizeLimit(MaximumUpload), RequestFormLimits(MultipartBodyLengthLimit = MaximumUpload)]
    public async Task<UploadResultDto> UploadFirstPages(int id, [FromForm] List<IFormFile> files, CancellationToken ct) =>
        await mediator.Send(new UploadFirstPagesCommand(id, await ReadAsync(files, ct)), ct);

    /// <summary>Step 2, a pile: answer pages of many books. Each page joins the book of this batch its barcode names; the rest wait for a person.</summary>
    [HttpPost("batches/{id:int}/answer-piles"), HasPermission(Permissions.ScanningManage), RequestSizeLimit(MaximumUpload), RequestFormLimits(MultipartBodyLengthLimit = MaximumUpload)]
    public async Task<UploadResultDto> UploadAnswerPiles(int id, [FromForm] List<IFormFile> files, CancellationToken ct) =>
        await mediator.Send(new UploadAnswerPilesCommand(id, await ReadAsync(files, ct)), ct);

    /// <summary>The piles of a batch and the pages no book was found for.</summary>
    [HttpGet("batches/{id:int}/answer-pages"), HasPermission(Permissions.ScanningView)]
    public Task<AnswerPagesDto> AnswerPages(int id, CancellationToken ct) => mediator.Send(new GetAnswerPagesQuery(id), ct);

    /// <summary>Tries the unmatched pages again, after more first pages were scanned. Returns how many found their book.</summary>
    [HttpPost("batches/{id:int}/sort-again"), HasPermission(Permissions.ScanningManage)]
    public async Task<object> SortAgain(int id, CancellationToken ct) => new { placed = await mediator.Send(new SortAgainCommand(id), ct) };

    [HttpGet("unmatched-pages/{id:int}/image"), HasPermission(Permissions.ScanningView), Produces("image/png")]
    public async Task<IActionResult> UnmatchedPageImage(int id, CancellationToken ct)
    {
        var image = await mediator.Send(new GetUnmatchedPageImageQuery(id), ct);
        Response.Headers.CacheControl = "no-store";
        return File(image.Content, image.ContentType);
    }

    public sealed record PlacePageRequest(int AnswerBookId, string Reason);

    /// <summary>Puts a page whose barcode could not be used into a book of the batch, with the reason.</summary>
    [HttpPost("unmatched-pages/{id:int}/place"), HasPermission(Permissions.ScanningManage)]
    public async Task<IActionResult> PlacePage(int id, PlacePageRequest r, CancellationToken ct) { await mediator.Send(new PlacePageCommand(id, r.AnswerBookId, r.Reason), ct); return NoContent(); }

    /// <summary>Sets aside a page that belongs to no book of the batch, with the reason.</summary>
    [HttpPost("unmatched-pages/{id:int}/set-aside"), HasPermission(Permissions.ScanningManage)]
    public async Task<IActionResult> SetPageAside(int id, ReasonRequest r, CancellationToken ct) { await mediator.Send(new SetPageAsideCommand(id, r.Reason), ct); return NoContent(); }

    /// <summary>Reads the uploaded files. One too large to read is passed on empty, so the command reports it beside the others.</summary>
    internal static async Task<List<UploadFileInput>> ReadAsync(List<IFormFile>? files, CancellationToken ct)
    {
        if (files is null || files.Count == 0) throw new BusinessRuleException("Choose at least one file to upload.");
        var inputs = new List<UploadFileInput>();
        foreach (var file in files)
        {
            if (file.Length > UploadFileInput.MaximumBytes) { inputs.Add(new UploadFileInput(file.FileName, [], file.Length)); continue; }
            using var buffer = new MemoryStream((int)file.Length);
            await file.CopyToAsync(buffer, ct);
            inputs.Add(new UploadFileInput(file.FileName, buffer.ToArray()));
        }
        return inputs;
    }

    [HttpGet("barcodes"), HasPermission(Permissions.ScanningView, Permissions.BarcodeInventoryManage)]
    public Task<PagedResult<BarcodeInventoryItemDto>> Barcodes([FromQuery] GetBarcodeInventoryQuery query, CancellationToken ct) => mediator.Send(query, ct);

    [HttpGet("barcodes/summary"), HasPermission(Permissions.ScanningView, Permissions.BarcodeInventoryManage)]
    public Task<IReadOnlyList<BarcodeInventorySummaryDto>> BarcodeSummary(CancellationToken ct) => mediator.Send(new GetBarcodeInventorySummaryQuery(), ct);

    /// <summary>Imports issued serial numbers for an examination from a CSV or Excel file with a Serial column and an optional Centre column.</summary>
    [HttpPost("barcodes/import"), HasPermission(Permissions.BarcodeInventoryManage), RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<BarcodeImportResultDto> ImportBarcodes([FromForm] int examinationId, IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0) throw new BusinessRuleException("Choose a file to import.");
        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, ct);
        return await mediator.Send(new ImportBarcodeListCommand(examinationId, buffer.ToArray()), ct);
    }

    /// <summary>Adds a range of serial numbers, such as PB000001 to PB000500.</summary>
    [HttpPost("barcodes/range"), HasPermission(Permissions.BarcodeInventoryManage)]
    public Task<BarcodeImportResultDto> AddRange(RangeRequest r, CancellationToken ct) =>
        mediator.Send(new AddBarcodeRangeCommand(r.ExaminationId, r.Prefix, r.First, r.Last, r.Width, r.Centre), ct);

    /// <summary>Voids a serial number that is not on a book, for example one printed by mistake.</summary>
    [HttpPost("barcodes/{id:int}/void"), HasPermission(Permissions.BarcodeInventoryManage)]
    public async Task<IActionResult> VoidBarcode(int id, ReasonRequest r, CancellationToken ct)
    {
        await mediator.Send(new VoidBarcodeCommand(id, r.Reason), ct);
        return NoContent();
    }
}

/// <summary>Digital answer books: verification, page inventory, corrections, approval and hand-over to evaluation.</summary>
[ApiController, Route("api/answer-books"), Produces("application/json")]
public sealed class AnswerBooksController(ISender mediator) : ControllerBase
{
    public sealed record BarcodeRequest(string Serial, string Reason, byte[] RowVersion);
    public sealed record CoverRequest(IReadOnlyList<CoverFieldInput> Fields, string? Reason, byte[] RowVersion);
    public sealed record ClassifyRequest(PageClassification Classification, string Reason, int? DocumentPageNumber);
    public sealed record InventoryRequest(InventoryStatus Status, string? Note);
    public sealed record ApproveAnswerBookRequest(string? Comment, byte[] RowVersion);
    public sealed record DecisionRequest(string Reason, byte[] RowVersion);

    [HttpGet, HasPermission(Permissions.ScanningView)]
    public Task<PagedResult<AnswerBookListItemDto>> List([FromQuery] GetAnswerBooksQuery query, CancellationToken ct) => mediator.Send(query, ct);

    /// <summary>Verified books waiting for a second person to approve them.</summary>
    [HttpGet("approval-queue"), HasPermission(Permissions.AnswerBooksApprove)]
    public Task<PagedResult<AnswerBookListItemDto>> ApprovalQueue([FromQuery] GetApprovalQueueQuery query, CancellationToken ct) => mediator.Send(query, ct);

    /// <summary>Approved books, and those handed to evaluation.</summary>
    [HttpGet("ready"), HasPermission(Permissions.ScanningView)]
    public Task<PagedResult<ReadyBookDto>> Ready([FromQuery] GetReadyAnswerBooksQuery query, CancellationToken ct) => mediator.Send(query, ct);

    /// <summary>Hands approved books to evaluation where the paper now has an approved answer key and rubric.</summary>
    [HttpPost("ready/hand-over"), HasPermission(Permissions.AnswerBooksApprove)]
    public async Task<object> HandOver([FromQuery] int? paperId, CancellationToken ct) => new { moved = await mediator.Send(new HandOverApprovedBooksCommand(paperId), ct) };

    /// <summary>The booklet: barcode, candidate, registration, paper version, files, cover fields, latest checks and page counts.</summary>
    [HttpGet("{id:int}"), HasPermission(Permissions.ScanningView)]
    public Task<AnswerBookDto> Get(int id, CancellationToken ct) => mediator.Send(new GetAnswerBookQuery(id), ct);

    /// <summary>Every page with its classification and measures, and the anomalies found.</summary>
    [HttpGet("{id:int}/pages"), HasPermission(Permissions.ScanningView)]
    public Task<PageInventoryDto> Pages(int id, CancellationToken ct) => mediator.Send(new GetPageInventoryQuery(id), ct);

    [HttpGet("{id:int}/history"), HasPermission(Permissions.ScanningView)]
    public Task<AnswerBookHistoryDto> History(int id, CancellationToken ct) => mediator.Send(new GetAnswerBookHistoryQuery(id), ct);

    [HttpGet("{id:int}/pages/{pageId:int}/thumbnail"), HasPermission(Permissions.ScanningView), Produces("image/jpeg")]
    public async Task<IActionResult> Thumbnail(int id, int pageId, CancellationToken ct) => Image(await mediator.Send(new GetPageImageQuery(id, pageId, false), ct));

    /// <summary>The page rendered from the original scan.</summary>
    [HttpGet("{id:int}/pages/{pageId:int}/image"), HasPermission(Permissions.ScanningView), Produces("image/png")]
    public async Task<IActionResult> PageImage(int id, int pageId, CancellationToken ct) => Image(await mediator.Send(new GetPageImageQuery(id, pageId, true), ct));

    /// <summary>The part of the cover a field was read from.</summary>
    [HttpGet("{id:int}/cover/{field}/image"), HasPermission(Permissions.ScanningView), Produces("image/png")]
    public async Task<IActionResult> CoverImage(int id, CoverField field, CancellationToken ct) => Image(await mediator.Send(new GetCoverFieldImageQuery(id, field), ct));

    [HttpGet("{id:int}/barcodes/{barcodeId:int}/image"), HasPermission(Permissions.ScanningView), Produces("image/png")]
    public async Task<IActionResult> BarcodeImage(int id, int barcodeId, CancellationToken ct) => Image(await mediator.Send(new GetBarcodeImageQuery(id, barcodeId), ct));

    /// <summary>The original scan, unchanged. Every download is recorded in the audit log.</summary>
    [HttpGet("{id:int}/files/{fileId:int}/original"), HasPermission(Permissions.ScanningView)]
    public async Task<IActionResult> Original(int id, int fileId, CancellationToken ct)
    {
        var file = await mediator.Send(new DownloadScannedFileQuery(id, fileId), ct);
        return File(file.Content, file.ContentType, file.FileName);
    }

    /// <summary>Step 2, one book: scanned answer pages added after the pages the book already has, in the order sent.</summary>
    [HttpPost("{id:int}/answer-pages"), HasPermission(Permissions.ScanningManage), RequestSizeLimit(300L * 1024 * 1024), RequestFormLimits(MultipartBodyLengthLimit = 300L * 1024 * 1024)]
    public async Task<UploadResultDto> AddAnswerPages(int id, [FromForm] List<IFormFile> files, CancellationToken ct) =>
        await mediator.Send(new AddAnswerPagesCommand(id, await ScanningController.ReadAsync(files, ct)), ct);

    /// <summary>Reads the book again. Values a person entered or confirmed, and pages they settled, are kept.</summary>
    [HttpPost("{id:int}/reprocess"), HasPermission(Permissions.ScanningManage)]
    public async Task<IActionResult> Reprocess(int id, CancellationToken ct) { await mediator.Send(new ReprocessAnswerBookCommand(id), ct); return NoContent(); }

    /// <summary>Runs the PBTE record checks again, after corrections.</summary>
    [HttpPost("{id:int}/verify"), HasPermission(Permissions.ScanningManage, Permissions.AnswerBooksResolveExceptions)]
    public async Task<IActionResult> Verify(int id, CancellationToken ct) { await mediator.Send(new VerifyAnswerBookCommand(id), ct); return NoContent(); }

    /// <summary>Types the serial number printed on the book. It is checked against the inventory at once.</summary>
    [HttpPut("{id:int}/barcode"), HasPermission(Permissions.ScanningManage)]
    public async Task<object> EnterBarcode(int id, BarcodeRequest r, CancellationToken ct) =>
        new { validation = await mediator.Send(new EnterBarcodeCommand(id, r.Serial, r.Reason, r.RowVersion), ct) };

    /// <summary>Saves the cover form. Changing a value read from the cover needs a reason; confirming it does not.</summary>
    [HttpPut("{id:int}/cover"), HasPermission(Permissions.ScanningManage)]
    public async Task<IActionResult> SaveCover(int id, CoverRequest r, CancellationToken ct)
    {
        await mediator.Send(new SaveCoverFieldsCommand(id, r.Fields, r.Reason, r.RowVersion), ct);
        return NoContent();
    }

    /// <summary>Settles what a page is: written, blank, unreadable, damaged or a duplicate. A reason is required.</summary>
    [HttpPost("{id:int}/pages/{pageId:int}/classification"), HasPermission(Permissions.ScanningManage)]
    public async Task<IActionResult> Classify(int id, int pageId, ClassifyRequest r, CancellationToken ct)
    {
        await mediator.Send(new ClassifyPageCommand(id, pageId, r.Classification, r.Reason, r.DocumentPageNumber), ct);
        return NoContent();
    }

    /// <summary>Records evidence of missing sheets, or clears it. The system never names a missing page by itself.</summary>
    [HttpPost("{id:int}/inventory"), HasPermission(Permissions.ScanningManage)]
    public async Task<IActionResult> Inventory(int id, InventoryRequest r, CancellationToken ct)
    {
        await mediator.Send(new RecordInventoryCommand(id, r.Status, r.Note), ct);
        return NoContent();
    }

    /// <summary>The twelve checks before approval, and whether the current user may approve.</summary>
    [HttpGet("{id:int}/checklist"), HasPermission(Permissions.ScanningView)]
    public Task<ApprovalChecklistDto> Checklist(int id, CancellationToken ct) => mediator.Send(new GetApprovalChecklistQuery(id), ct);

    /// <summary>Approves a verified book. Refused to anyone who worked on it.</summary>
    [HttpPost("{id:int}/approve"), HasPermission(Permissions.AnswerBooksApprove)]
    public async Task<object> Approve(int id, ApproveAnswerBookRequest r, CancellationToken ct) => new { status = await mediator.Send(new ApproveAnswerBookCommand(id, r.Comment, r.RowVersion), ct) };

    /// <summary>Rejects a book, for example a second scan of the same book. It is never evaluated.</summary>
    [HttpPost("{id:int}/reject"), HasPermission(Permissions.AnswerBooksApprove)]
    public async Task<IActionResult> Reject(int id, DecisionRequest r, CancellationToken ct) { await mediator.Send(new RejectAnswerBookCommand(id, r.Reason, r.RowVersion), ct); return NoContent(); }

    /// <summary>Sends a verified book back with a note of what to look at again.</summary>
    [HttpPost("{id:int}/return"), HasPermission(Permissions.AnswerBooksApprove)]
    public async Task<IActionResult> Return(int id, DecisionRequest r, CancellationToken ct) { await mediator.Send(new ReturnAnswerBookCommand(id, r.Reason, r.RowVersion), ct); return NoContent(); }

    private FileContentResult Image(StoredImageDto image)
    {
        Response.Headers.CacheControl = "private, max-age=300";
        return File(image.Content, image.ContentType);
    }
}

/// <summary>Exceptions raised on answer books, and their resolution.</summary>
[ApiController, Route("api/answer-book-exceptions"), Produces("application/json")]
public sealed class AnswerBookExceptionsController(ISender mediator) : ControllerBase
{
    public sealed record AcceptRequest(string Reason);

    [HttpGet, HasPermission(Permissions.ScanningView)]
    public Task<PagedResult<ExceptionDto>> List([FromQuery] GetExceptionsQuery query, CancellationToken ct) => mediator.Send(query, ct);

    [HttpGet("summary"), HasPermission(Permissions.ScanningView)]
    public Task<ExceptionSummaryDto> Summary([FromQuery] int? batchId, CancellationToken ct) => mediator.Send(new GetExceptionSummaryQuery(batchId), ct);

    [HttpGet("{id:int}"), HasPermission(Permissions.ScanningView)]
    public Task<ExceptionDto> Get(int id, CancellationToken ct) => mediator.Send(new GetExceptionQuery(id), ct);

    /// <summary>Accepts the finding as it stands, with a reason. Critical exceptions need the Resolve critical exceptions permission.</summary>
    [HttpPost("{id:int}/accept"), HasPermission(Permissions.AnswerBooksResolveExceptions, Permissions.AnswerBooksResolveCritical)]
    public async Task<IActionResult> Accept(int id, AcceptRequest r, CancellationToken ct) { await mediator.Send(new AcceptExceptionCommand(id, r.Reason), ct); return NoContent(); }
}
