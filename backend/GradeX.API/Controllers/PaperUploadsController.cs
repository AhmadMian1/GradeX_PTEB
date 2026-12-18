using GradeX.API.Security;
using GradeX.Application.Common;
using GradeX.Application.Features.PaperUploads;
using GradeX.Domain.Academics;
using GradeX.Domain.Identity;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace GradeX.API.Controllers;

/// <summary>
/// Official question papers: upload, automatic reading, review of the extracted details, and creation of the
/// examination from them. Reading runs on this server; files are never sent elsewhere.
/// </summary>
[ApiController, Route("api/paper-uploads"), Produces("application/json")]
public sealed class PaperUploadsController(ISender mediator) : ControllerBase
{
    private const int MaximumBytes = 20 * 1024 * 1024;

    public sealed record SaveFieldsRequest(IReadOnlyList<FieldInput> Fields, byte[] RowVersion);
    public sealed record RowVersionRequest(byte[] RowVersion);

    [HttpGet, HasPermission(Permissions.PapersView)]
    public Task<PagedResult<PaperUploadListItemDto>> List([FromQuery] GetPaperUploadsQuery query, CancellationToken ct) => mediator.Send(query, ct);

    /// <summary>The file with its form: every field with the value read, its confidence, and anything that must be put right.</summary>
    [HttpGet("{id:int}"), HasPermission(Permissions.PapersView)]
    public Task<PaperUploadDto> Get(int id, CancellationToken ct) => mediator.Send(new GetPaperUploadQuery(id), ct);

    /// <summary>Every reading of the file, and every value each field has had, with who set it.</summary>
    [HttpGet("{id:int}/history"), HasPermission(Permissions.PapersView)]
    public Task<PaperUploadHistoryDto> History(int id, CancellationToken ct) => mediator.Send(new GetPaperUploadHistoryQuery(id), ct);

    /// <summary>One page of the original as a PNG image, for viewing beside the form.</summary>
    [HttpGet("{id:int}/pages/{page:int}"), HasPermission(Permissions.PapersView), Produces("image/png")]
    public async Task<IActionResult> Page(int id, int page, CancellationToken ct) => File(await mediator.Send(new GetPaperUploadPageQuery(id, page), ct), "image/png");

    /// <summary>The original file. Every download is recorded in the audit log.</summary>
    [HttpGet("{id:int}/original"), HasPermission(Permissions.PapersView)]
    public async Task<IActionResult> Original(int id, CancellationToken ct)
    {
        var file = await mediator.Send(new DownloadPaperUploadQuery(id), ct);
        return File(file.Content, file.ContentType, file.FileName);
    }

    /// <summary>Uploads a PDF, JPG or PNG of up to 20 MB and starts reading it. Give paperId when it is the original of an existing paper.</summary>
    [HttpPost, HasPermission(Permissions.PapersManage), RequestSizeLimit(MaximumBytes + 65536)]
    public async Task<IdResponse> Upload(IFormFile file, [FromForm] int? paperId, CancellationToken ct)
    {
        if (file is null || file.Length == 0) throw new BusinessRuleException("Choose a file to upload.");
        if (file.Length > MaximumBytes) throw new BusinessRuleException("The file is larger than 20 MB.");
        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, ct);
        return new IdResponse(await mediator.Send(new UploadPaperCommand(file.FileName, buffer.ToArray(), paperId), ct));
    }

    /// <summary>Reads the file again. Values someone entered or confirmed are kept.</summary>
    [HttpPost("{id:int}/read"), HasPermission(Permissions.PapersManage)]
    public async Task<IActionResult> ReadAgain(int id, CancellationToken ct)
    {
        await mediator.Send(new ReadPaperAgainCommand(id), ct);
        return NoContent();
    }

    /// <summary>Saves the form as a draft. Typing or ticking a field confirms it.</summary>
    [HttpPut("{id:int}/fields"), HasPermission(Permissions.PapersManage)]
    public async Task<IActionResult> SaveFields(int id, SaveFieldsRequest r, CancellationToken ct)
    {
        await mediator.Send(new SavePaperFieldsCommand(id, r.Fields, r.RowVersion), ct);
        return NoContent();
    }

    /// <summary>Creates or extends the examination and its subject, and attaches the file to a draft paper version. Every field must be valid and confirmed.</summary>
    [HttpPost("{id:int}/verify"), HasPermission(Permissions.PapersManage), HasPermission(Permissions.ExaminationsManage)]
    public Task<VerifiedPaperDto> Verify(int id, RowVersionRequest r, CancellationToken ct) => mediator.Send(new VerifyPaperUploadCommand(id, r.RowVersion), ct);

    /// <summary>Discards an unverified file and deletes it from storage. The record stays in the history.</summary>
    [HttpPost("{id:int}/discard"), HasPermission(Permissions.PapersManage)]
    public async Task<IActionResult> Discard(int id, CancellationToken ct)
    {
        await mediator.Send(new DiscardPaperUploadCommand(id), ct);
        return NoContent();
    }
}
