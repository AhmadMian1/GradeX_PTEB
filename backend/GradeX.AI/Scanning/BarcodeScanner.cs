using SkiaSharp;
using ZXing;
using ZXing.Common;

namespace GradeX.AI.Scanning;

/// <summary>Line: the row of the page the barcode was read along.</summary>
internal sealed record BarcodeFound(string Value, string Format, SKRectI Area, int Line);

/// <summary>Finds a one-dimensional barcode with ZXing. Answer-book serials use Code 128, Code 39 or Interleaved 2 of 5.</summary>
internal static class BarcodeScanner
{
    private static readonly List<BarcodeFormat> Formats =
    [
        BarcodeFormat.CODE_128, BarcodeFormat.CODE_39, BarcodeFormat.CODE_93, BarcodeFormat.ITF, BarcodeFormat.CODABAR,
        BarcodeFormat.EAN_13, BarcodeFormat.EAN_8, BarcodeFormat.UPC_A
    ];

    private static readonly List<BarcodeFormat> PageFormats = [BarcodeFormat.CODE_128, BarcodeFormat.CODE_39];

    /// <summary>Reads every barcode in the area, trying harder and turned when the first look finds nothing.</summary>
    public static IReadOnlyList<BarcodeFound> Find(SKBitmap page, SKRectI area) => Find(page, area, Formats);

    /// <summary>
    /// Reads barcodes anywhere on an inside page. Only formats with a check digit or fixed framing are tried, because ruled
    /// lines and handwriting can look like the looser ones. A barcode printed along the page is found too, unless only
    /// those across it are asked for; the area is only right for a barcode across the page.
    /// </summary>
    public static IReadOnlyList<BarcodeFound> FindOnPage(SKBitmap page, bool acrossOnly = false) =>
        [.. Find(page, new SKRectI(0, 0, page.Width, page.Height), PageFormats, acrossOnly).Where(b => b.Value.Length >= 4)];

    private static IReadOnlyList<BarcodeFound> Find(SKBitmap page, SKRectI area, List<BarcodeFormat> formats, bool acrossOnly = false)
    {
        area.Intersect(new SKRectI(0, 0, page.Width, page.Height));
        if (area.Width < 20 || area.Height < 10) return [];
        using var crop = ScanImage.Crop(page, area);
        var found = Decode(crop, area, formats, tryHarder: false, acrossOnly);
        return found.Count > 0 ? found : Decode(crop, area, formats, tryHarder: true, acrossOnly);
    }

    private static List<BarcodeFound> Decode(SKBitmap crop, SKRectI area, List<BarcodeFormat> formats, bool tryHarder, bool acrossOnly)
    {
        var reader = new BarcodeReaderGeneric
        {
            AutoRotate = tryHarder && !acrossOnly,
            Options = new DecodingOptions { PossibleFormats = formats, TryHarder = tryHarder, TryInverted = false }
        };
        var luminance = new byte[crop.Width * crop.Height];
        var pixels = crop.Pixels;
        for (var i = 0; i < pixels.Length; i++)
            luminance[i] = (byte)((pixels[i].Red * 299 + pixels[i].Green * 587 + pixels[i].Blue * 114) / 1000);
        var results = reader.DecodeMultiple(new RGBLuminanceSource(luminance, crop.Width, crop.Height, RGBLuminanceSource.BitmapFormat.Gray8)) ?? [];
        return [.. results
            .Where(r => !string.IsNullOrWhiteSpace(r.Text) && !(acrossOnly && ReadTurned(r)))
            .Select(r => new BarcodeFound(r.Text.Trim(), Name(r.BarcodeFormat), Bounds(r, area, crop.Height),
                r.ResultPoints?.FirstOrDefault(p => p is not null) is { } point ? area.Top + (int)point.Y : area.MidY))];
    }

    /// <summary>When it tries harder ZXing turns the picture itself, and the points it reports are those of the turned one.</summary>
    private static bool ReadTurned(Result result) =>
        result.ResultMetadata is { } about && about.TryGetValue(ResultMetadataType.ORIENTATION, out var turn) && Convert.ToInt32(turn) % 180 != 0;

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
