using GradeX.API.Security;
using GradeX.Application.Common;
using GradeX.Application.Features.FrontPages;
using GradeX.Application.Features.Scanning;
using GradeX.Domain.FrontPages;
using GradeX.Domain.Identity;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace GradeX.API.Controllers;

/// <summary>Scanning a student answer sheet's front page on its own: upload, read on this server, correct, confirm and save.</summary>
[ApiController, Route("api/front-pages"), Produces("application/json")]
public sealed class FrontPagesController(ISender mediator) : ControllerBase
{
    public sealed record SaveFrontPageRequest(IReadOnlyList<FrontPageFieldInput> Fields, bool SameRollAndSubjectAccepted, byte[] RowVersion);
    public sealed record CancelFrontPageRequest(string? Reason, byte[] RowVersion);

    [HttpGet, HasPermission(Permissions.FrontPagesView)]
    public Task<PagedResult<FrontPageListItemDto>> List([FromQuery] GetFrontPagesQuery query, CancellationToken ct) => mediator.Send(query, ct);

    [HttpGet("summary"), HasPermission(Permissions.FrontPagesView)]
    public Task<FrontPageSummaryDto> Summary(CancellationToken ct) => mediator.Send(new GetFrontPageSummaryQuery(), ct);

    [HttpGet("{id:int}"), HasPermission(Permissions.FrontPagesView)]
    public Task<FrontPageDto> Get(int id, CancellationToken ct) => mediator.Send(new GetFrontPageQuery(id), ct);

    /// <summary>The original image as uploaded, decrypted for viewing.</summary>
    [HttpGet("{id:int}/image"), HasPermission(Permissions.FrontPagesView)]
    public async Task<IActionResult> Image(int id, CancellationToken ct)
    {
        var image = await mediator.Send(new GetFrontPageImageQuery(id), ct);
        Response.Headers.CacheControl = "private, no-store";
        return File(image.Content, image.ContentType);
    }

    /// <summary>Uploads one JPG or PNG image of a front page, reads it, and returns the record to review. 201 even when nothing could be read.</summary>
    [HttpPost, HasPermission(Permissions.FrontPagesScan), RequestSizeLimit(FrontPageRules.MaximumBytes + 65536), ProducesResponseType<FrontPageDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Upload(IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0) throw new BusinessRuleException("Choose an image of the front page.");
        if (file.Length > FrontPageRules.MaximumBytes) throw new BusinessRuleException("The image is larger than 15 MB. Scan it at 200 to 300 dpi and try again.");
        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, ct);
        var result = await mediator.Send(new UploadFrontPageCommand(new UploadFileInput(file.FileName, buffer.ToArray())), ct);
        return CreatedAtAction(nameof(Get), new { id = result.Id }, result);
    }

    /// <summary>Saves the confirmed details. 400 lists problems by detail; 409 means the answer book is already saved.</summary>
    [HttpPost("{id:int}/save"), HasPermission(Permissions.FrontPagesScan)]
    public Task<FrontPageDto> Save(int id, SaveFrontPageRequest r, CancellationToken ct) =>
        mediator.Send(new SaveFrontPageCommand(id, r.Fields, r.SameRollAndSubjectAccepted, r.RowVersion), ct);

    [HttpPost("{id:int}/cancel"), HasPermission(Permissions.FrontPagesScan)]
    public async Task<IActionResult> Cancel(int id, CancelFrontPageRequest r, CancellationToken ct)
    {
        await mediator.Send(new CancelFrontPageCommand(id, r.Reason, r.RowVersion), ct);
        return NoContent();
    }
}
