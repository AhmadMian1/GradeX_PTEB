using GradeX.Application.Common;
using PDFtoImage;
using SkiaSharp;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Exceptions;

namespace GradeX.AI.Documents;

public sealed class DocumentInspector : IDocumentInspector
{
    public const string Pdf = "application/pdf", Png = "image/png", Jpeg = "image/jpeg";
    public const int MaximumPages = 30;
    private const int MaximumSide = 10_000, MaximumPixels = 60_000_000, ViewWidth = 1200;
    // PDFium is not thread-safe.
    internal static readonly Lock PdfLock = new();

    public DocumentInfo Inspect(byte[] content) => Inspect(content, MaximumPages, "A question paper");

    /// <param name="maximumPages">The most pages a PDF of this kind may have.</param>
    /// <param name="kind">What the document is, to explain the page limit.</param>
    internal static DocumentInfo Inspect(byte[] content, int maximumPages, string kind)
    {
        if (content.AsSpan().StartsWith("%PDF-"u8)) return new DocumentInfo(Pdf, CountPages(content, maximumPages, kind));
        var type = content.AsSpan().StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]) ? Png
            : content.AsSpan().StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]) ? Jpeg
            : throw new BusinessRuleException("Upload a PDF, JPG or PNG file.");
        using var codec = SKCodec.Create(new SKMemoryStream(content)) ?? throw new BusinessRuleException("This image is damaged and cannot be opened.");
        var size = codec.Info;
        if (size.Width > MaximumSide || size.Height > MaximumSide || (long)size.Width * size.Height > MaximumPixels)
            throw new BusinessRuleException("This image is too large. Scan at 300 dpi.");
        if (size.Width < 600 || size.Height < 600) throw new BusinessRuleException("This image is too small to read. Scan at 300 dpi.");
        return new DocumentInfo(type, 1);
    }

    private static int CountPages(byte[] content, int maximumPages, string kind)
    {
        int pages;
        try
        {
            using var document = PdfDocument.Open(content);
            pages = document.NumberOfPages;
        }
        catch (PdfDocumentEncryptedException) { throw new BusinessRuleException("This PDF is protected with a password. Upload an unprotected copy."); }
        catch (Exception) { throw new BusinessRuleException("This PDF is damaged and cannot be opened."); }
        return pages switch
        {
            0 => throw new BusinessRuleException("This PDF has no pages."),
            _ when pages > maximumPages => throw new BusinessRuleException($"This PDF has {pages} pages. {kind} may have at most {maximumPages}."),
            _ => pages
        };
    }

    public byte[] RenderPage(byte[] content, string contentType, int page)
    {
        using var bitmap = Load(content, contentType, page, new RenderOptions(Width: ViewWidth, WithAspectRatio: true));
        if (bitmap.Width <= ViewWidth) return Encode(bitmap);
        using var smaller = bitmap.Resize(new SKImageInfo(ViewWidth, bitmap.Height * ViewWidth / bitmap.Width), new SKSamplingOptions(SKCubicResampler.Mitchell));
        return Encode(smaller);
    }

    /// <summary>A page at a resolution that suits OCR.</summary>
    internal static byte[] RenderForRecognition(byte[] content, string contentType, int page)
    {
        using var bitmap = Load(content, contentType, page, new RenderOptions(Dpi: 300));
        return Encode(bitmap);
    }

    internal static SKBitmap Load(byte[] content, string contentType, int page, RenderOptions options)
    {
        if (contentType != Pdf) return LoadImage(content);
        lock (PdfLock) return Conversion.ToImage(content, page - 1, options: options);
    }

    /// <summary>Phones store photos sideways with a note on how to turn them.</summary>
    private static SKBitmap LoadImage(byte[] content)
    {
        using var codec = SKCodec.Create(new SKMemoryStream(content));
        var bitmap = SKBitmap.Decode(codec);
        var degrees = codec.EncodedOrigin switch { SKEncodedOrigin.RightTop => 90, SKEncodedOrigin.BottomRight => 180, SKEncodedOrigin.LeftBottom => 270, _ => 0 };
        if (degrees == 0) return bitmap;
        var turned = degrees == 180 ? new SKBitmap(bitmap.Width, bitmap.Height) : new SKBitmap(bitmap.Height, bitmap.Width);
        using (bitmap)
        using (var canvas = new SKCanvas(turned))
        {
            canvas.Translate(turned.Width / 2f, turned.Height / 2f);
            canvas.RotateDegrees(degrees);
            canvas.DrawBitmap(bitmap, -bitmap.Width / 2f, -bitmap.Height / 2f, new SKSamplingOptions(SKCubicResampler.Mitchell));
        }
        return turned;
    }

    private static byte[] Encode(SKBitmap bitmap)
    {
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 80);
        return data.ToArray();
    }
}
