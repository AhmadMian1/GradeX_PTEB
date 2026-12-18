using SkiaSharp;
using ZXing;
using ZXing.Common;

namespace GradeX.AI.Scanning;

internal sealed record BarcodeFound(string Value, string Format, SKRectI Area);

/// <summary>Finds a one-dimensional barcode with ZXing. Answer-book serials use Code 128, Code 39 or Interleaved 2 of 5.</summary>
internal static class BarcodeScanner
{
    private static readonly List<BarcodeFormat> Formats =
    [
        BarcodeFormat.CODE_128, BarcodeFormat.CODE_39, BarcodeFormat.CODE_93, BarcodeFormat.ITF, BarcodeFormat.CODABAR,
        BarcodeFormat.EAN_13, BarcodeFormat.EAN_8, BarcodeFormat.UPC_A
    ];

    /// <summary>Reads every barcode in the area, trying harder and turned when the first look finds nothing.</summary>
    public static IReadOnlyList<BarcodeFound> Find(SKBitmap page, SKRectI area)
    {
        area.Intersect(new SKRectI(0, 0, page.Width, page.Height));
        if (area.Width < 20 || area.Height < 10) return [];
        using var crop = ScanImage.Crop(page, area);
        var found = Decode(crop, area, tryHarder: false);
        return found.Count > 0 ? found : Decode(crop, area, tryHarder: true);
    }

    private static List<BarcodeFound> Decode(SKBitmap crop, SKRectI area, bool tryHarder)
    {
        var reader = new BarcodeReaderGeneric
        {
            AutoRotate = tryHarder,
            Options = new DecodingOptions { PossibleFormats = Formats, TryHarder = tryHarder, TryInverted = false }
        };
        var luminance = new byte[crop.Width * crop.Height];
        var pixels = crop.Pixels;
        for (var i = 0; i < pixels.Length; i++)
            luminance[i] = (byte)((pixels[i].Red * 299 + pixels[i].Green * 587 + pixels[i].Blue * 114) / 1000);
        var results = reader.DecodeMultiple(new RGBLuminanceSource(luminance, crop.Width, crop.Height, RGBLuminanceSource.BitmapFormat.Gray8)) ?? [];
        return [.. results
            .Where(r => !string.IsNullOrWhiteSpace(r.Text))
            .Select(r => new BarcodeFound(r.Text.Trim(), Name(r.BarcodeFormat), Bounds(r, area, crop.Height)))];
    }

    private static string Name(BarcodeFormat format) => format switch
    {
        BarcodeFormat.CODE_128 => "Code 128", BarcodeFormat.CODE_39 => "Code 39", BarcodeFormat.CODE_93 => "Code 93",
        BarcodeFormat.ITF => "Interleaved 2 of 5", BarcodeFormat.CODABAR => "Codabar", BarcodeFormat.EAN_13 => "EAN-13",
        BarcodeFormat.EAN_8 => "EAN-8", BarcodeFormat.UPC_A => "UPC-A", _ => format.ToString()
    };

    /// <summary>ZXing reports points on the scan line; the bars run above and below it.</summary>
    private static SKRectI Bounds(Result result, SKRectI area, int height)
    {
        var points = result.ResultPoints?.Where(p => p is not null).ToList() ?? [];
        if (points.Count == 0) return area;
        float left = points.Min(p => p.X), right = points.Max(p => p.X), middle = points.Average(p => p.Y);
        var margin = (right - left) * 0.08f;
        return SKRectI.Round(new SKRect(area.Left + left - margin, area.Top + Math.Max(0, middle - height * 0.6f),
            area.Left + right + margin, area.Top + Math.Min(height, middle + height * 0.6f)));
    }
}
