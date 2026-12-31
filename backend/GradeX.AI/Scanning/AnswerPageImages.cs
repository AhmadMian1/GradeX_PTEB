using GradeX.Application.Common;
using SkiaSharp;

namespace GradeX.AI.Scanning;

/// <summary>Turns each page of an uploaded file of answer pages into a stored JPEG and a small thumbnail. Runs on this server only.</summary>
public sealed class AnswerPageImages : IAnswerPageImages
{
    /// <summary>300 dpi across an A4 page: what the AI needs to read handwriting.</summary>
    private const int PageWidth = 2480, ThumbnailWidth = 240;

    public int MaximumPages => AnswerBookReader.PageLimit;

    public DocumentInfo Inspect(byte[] content) => Documents.DocumentInspector.Inspect(content, AnswerBookReader.PageLimit, "A file of answer pages");

    public PreparedPage Prepare(ScanPageSource page)
    {
        using var rendered = AnswerBookReader.Render(page, 300, PageWidth);
        using var stored = rendered.Width > PageWidth * 1.5 ? ScanImage.Resize(rendered, PageWidth) : null;
        var image = stored ?? rendered;
        // The thumbnail shows the page as it will be sent: a header with the roll number and name painted over.
        using var anonymous = image.Copy();
        var inside = PageHeaders.MakeAnonymous(anonymous);
        using var thumbnail = ScanImage.Resize(anonymous, ThumbnailWidth);
        return new PreparedPage(ScanImage.Jpeg(image, 85), ScanImage.Jpeg(thumbnail, 70), inside);
    }
}
