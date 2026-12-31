using GradeX.Application.Common;
using SkiaSharp;

namespace GradeX.AI.Scanning;

/// <summary>
/// Prepares an inside page for the AI service: turns it upright, paints over every barcode with the number printed beside
/// it, paints over a header that names the candidate ("Roll No", "Candidate's Name", "Subject"), and checks that no barcode can
/// still be read. A page that fails the check, or still looks like a cover, is not released.
/// </summary>
public sealed class AnonymousPageRenderer : IAnonymousPageRenderer
{
    /// <summary>The longest side the service accepts when a request holds many images. Handwriting stays clear at this size.</summary>
    private const int LongestSide = 2000;

    public byte[]? Render(ScanPageSource source, int rotationDegrees, bool expectBarcode)
    {
        using var rendered = AnswerBookReader.Render(source, 300, 2480);
        using var turned = rotationDegrees == 0 ? null : ScanImage.Upright(rendered, (360 - rotationDegrees) % 360);
        var page = turned ?? rendered;
        // A second cover, for example of another candidate's book, carries a name and a roll number; so does the header some
        // pages print above the answers, which is painted over. A page that still looks like a cover stays here.
        if (!PageHeaders.MakeAnonymous(page)) return null;
        using var clean = WithoutBarcodes(page, out var covered);
        if (covered == 0 && expectBarcode) return null;
        return BarcodeScanner.FindOnPage(clean).Count > 0 ? null : Encode(clean);
    }

    public byte[]? RenderCoverWriting(ScanPageSource cover, int rotationDegrees)
    {
        using var rendered = AnswerBookReader.Render(cover, 200, 1654);
        using var turned = rotationDegrees == 0 ? null : ScanImage.Upright(rendered, (360 - rotationDegrees) % 360);
        var page = turned ?? rendered;
        if (CoverTemplate.FindPrint(new ScanImage(page)) is not { } print) return null;
        using var crop = ScanImage.Crop(page, CoverTemplate.Place(CoverTemplate.Writing, print));
        return ScanImage.Jpeg(crop, 85);
    }

    /// <summary>A copy of the page with every barcode, across or along it, painted over.</summary>
    internal static SKBitmap WithoutBarcodes(SKBitmap page, out int covered)
    {
        using var copy = page.Copy();
        covered = PaintOver(copy);
        using var along = ScanImage.Upright(copy, 90);
        covered += PaintOver(along);
        return ScanImage.Upright(along, 270);
    }

    private static int PaintOver(SKBitmap page)
    {
        var found = BarcodeScanner.FindOnPage(page, acrossOnly: true);
        using var canvas = new SKCanvas(page);
        using var white = new SKPaint { Color = SKColors.White };
        foreach (var barcode in found) canvas.DrawRect(Cover(page, barcode), white);
        return found.Count;
    }

    private static byte[] Encode(SKBitmap page)
    {
        var longest = Math.Max(page.Width, page.Height);
        if (longest <= LongestSide) return ScanImage.Jpeg(page, 85);
        using var small = ScanImage.Resize(page, page.Width * LongestSide / longest);
        return ScanImage.Jpeg(small, 85);
    }

    /// <summary>
    /// The bars grown to their real height, with room for the number printed above or below them. ZXing reports only the
    /// line it read along, so rows are followed up and down for as long as they still look like bars.
    /// </summary>
    internal static SKRectI Cover(SKBitmap page, BarcodeFound found)
    {
        int left = Math.Max(0, found.Area.Left), right = Math.Min(page.Width - 1, found.Area.Right), middle = Math.Clamp(found.Line, 0, page.Height - 1);
        bool IsBarRow(int y)
        {
            var edges = 0;
            var dark = false;
            for (var x = left; x <= right; x++)
            {
                var c = page.GetPixel(x, y);
                var now = c.Red + c.Green + c.Blue < 330;
                if (now != dark) edges++;
                dark = now;
            }
            return edges >= 30;
        }
        int top = middle, bottom = middle;
        while (top > 0 && IsBarRow(top - 1)) top--;
        while (bottom < page.Height - 1 && IsBarRow(bottom + 1)) bottom++;
        var number = Math.Max(page.Height / 45, (bottom - top) * 2 / 3);
        var side = Math.Max(page.Width / 60, (right - left) / 12);
        return new SKRectI(Math.Max(0, left - side), Math.Max(0, top - number), Math.Min(page.Width, right + side), Math.Min(page.Height, bottom + number));
    }
}
