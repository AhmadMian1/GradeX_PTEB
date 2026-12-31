using GradeX.Domain.Scanning;
using SkiaSharp;

namespace GradeX.AI.Scanning;

internal sealed record PageMeasure(
    PageContent Content, double Confidence, double InkCoverage, double Sharpness, double Contrast, Readability Readability,
    int RotationDegrees, bool IsDamaged, bool LooksLikeCover, ulong[] Fingerprint, float[] Layout, string? Note);

/// <summary>
/// Measures one page scanned at about 150 dpi. Handwriting is found as dark strokes that are not the green print of the
/// answer book; ruled lines are left out even when printed in black. A page is called blank or written only when the
/// evidence is clear, otherwise uncertain, so a person looks at it.
/// </summary>
internal static class PageAnalyzer
{
    public const int Width = 1240;
    private const int Columns = 24, Rows = 34, LayoutColumns = 48, LayoutRows = 68;
    /// <summary>A cell counts as written when this share of it is ink.</summary>
    private const double CellInk = 0.012;
    private const int WrittenCells = 12, BlankCells = 1;
    /// <summary>Below these a written page is hard (poor) or impossible (unreadable) to read. Set from test scans.</summary>
    private const double PoorSharpness = 900, UnreadableSharpness = 250, PoorContrast = 90, UnreadableContrast = 45;

    public static PageMeasure Measure(SKBitmap page)
    {
        var turned = page.Width > page.Height * 1.1;
        var image = new ScanImage(page);
        int w = image.Width, h = image.Height;
        // Scanner edges and shadows are not writing.
        int left = w * 4 / 100, right = w - left, top = h * 3 / 100, bottom = h - top;
        var rules = RuledLines(image, left, right, top, bottom);

        var cells = new int[Columns * Rows];
        var layout = new float[LayoutColumns * LayoutRows];
        int cellWidth = (right - left + Columns - 1) / Columns, cellHeight = (bottom - top + Rows - 1) / Rows;
        long inkPixels = 0;
        for (var y = top; y < bottom; y++)
        {
            if (rules.Rows[y]) continue;
            var row = y * w;
            for (var x = left; x < right; x++)
                if (image.Ink[row + x] && !rules.Columns[x])
                {
                    cells[(y - top) / cellHeight * Columns + (x - left) / cellWidth]++;
                    layout[(y - top) * LayoutRows / (bottom - top) * LayoutColumns + (x - left) * LayoutColumns / (right - left)]++;
                    inkPixels++;
                }
        }
        var written = cells.Count(c => c >= cellWidth * cellHeight * CellInk);
        var coverage = (double)written / cells.Length;

        var (content, confidence) = written switch
        {
            >= WrittenCells => (PageContent.Written, Math.Min(0.99, 0.85 + written / 200.0)),
            <= BlankCells => (PageContent.Blank, written == 0 && inkPixels < cellWidth * cellHeight ? 0.98 : 0.9),
            _ => (PageContent.Uncertain, 0.5)
        };

        var contrast = Contrast(image, left, right, top, bottom);
        var sharpness = Sharpness(image, left, right, top, bottom);
        var readability = content == PageContent.Blank ? Readability.Good
            : sharpness < UnreadableSharpness || contrast < UnreadableContrast ? Readability.Unreadable
            : sharpness < PoorSharpness || contrast < PoorContrast ? Readability.Poor : Readability.Good;

        var cover = CoverEvidence(image, 0, h * 3 / 10) > 0.004;
        var rotation = turned ? 90 : 0;
        if (!turned && !cover && CoverEvidence(image, h * 7 / 10, h) > 0.004 && CoverEvidence(image, h * 7 / 10, h) > CoverEvidence(image, 0, h * 3 / 10) * 3)
        {
            rotation = 180;
            cover = true;
        }
        var damaged = Damaged(image, out var damage);

        var notes = new List<string>();
        if (turned) notes.Add("The page is scanned sideways.");
        else if (rotation == 180) notes.Add("The page is upside down.");
        if (damage is not null) notes.Add(damage);
        if (content == PageContent.Uncertain) notes.Add("Only a few marks were found: they may be writing or dirt on the page.");
        if (readability == Readability.Unreadable) notes.Add("The writing is too faint or blurred to read.");
        else if (readability == Readability.Poor) notes.Add("The writing is faint or blurred.");

        return new PageMeasure(content, Math.Round(confidence, 3), Math.Round(coverage, 4), Math.Round(sharpness, 1), Math.Round(contrast, 1),
            readability, rotation, damaged, cover, Fingerprint(page), layout, notes.Count == 0 ? null : string.Join(' ', notes));
    }

    /// <summary>Rows and columns that are mostly ink across the page are ruled lines or the margin line.</summary>
    private static (bool[] Rows, bool[] Columns) RuledLines(ScanImage image, int left, int right, int top, int bottom)
    {
        int w = image.Width;
        var rows = new bool[image.Height];
        var columns = new bool[w];
        var columnCounts = new int[w];
        for (var y = top; y < bottom; y++)
        {
            var count = 0;
            for (var x = left; x < right; x++)
                if (image.Ink[y * w + x]) { count++; columnCounts[x]++; }
            rows[y] = count > (right - left) * 0.35;
        }
        for (var x = left; x < right; x++) columns[x] = columnCounts[x] > (bottom - top) * 0.35;
        // The edge of a ruled line, blurred by scanning, is part of it.
        var thick = (bool[])rows.Clone();
        for (var y = 1; y < rows.Length - 1; y++) thick[y] = rows[y - 1] || rows[y] || rows[y + 1];
        var wide = (bool[])columns.Clone();
        for (var x = 1; x < columns.Length - 1; x++) wide[x] = columns[x - 1] || columns[x] || columns[x + 1];
        return (thick, wide);
    }

    /// <summary>Paper brightness minus ink darkness, 0 to 255.</summary>
    private static double Contrast(ScanImage image, int left, int right, int top, int bottom)
    {
        var histogram = new int[256];
        var total = 0;
        for (var y = top; y < bottom; y += 2)
            for (var x = left; x < right; x += 2) { histogram[image.Gray[y * image.Width + x]]++; total++; }
        return Percentile(histogram, total, 0.6) - Percentile(histogram, total, 0.003);
    }

    private static int Percentile(int[] histogram, int total, double share)
    {
        var target = total * share;
        var seen = 0;
        for (var i = 0; i < 256; i++)
            if ((seen += histogram[i]) >= target) return i;
        return 255;
    }

    /// <summary>Variance of the Laplacian over the strokes: sharp scans have crisp edges.</summary>
    private static double Sharpness(ScanImage image, int left, int right, int top, int bottom)
    {
        int w = image.Width;
        var g = image.Gray;
        double sum = 0, squares = 0;
        long count = 0;
        for (var y = top + 1; y < bottom - 1; y++)
            for (var x = left + 1; x < right - 1; x++)
            {
                var i = y * w + x;
                if (g[i] > 200 && g[i - 1] > 200 && g[i + 1] > 200) continue;
                double laplacian = g[i - 1] + g[i + 1] + g[i - w] + g[i + w] - 4 * g[i];
                sum += laplacian;
                squares += laplacian * laplacian;
                count++;
            }
        if (count < 500) return 0;
        var mean = sum / count;
        return squares / count - mean * mean;
    }

    /// <summary>
    /// Share of green print in a band that is not ruled lines: the heading and instructions of the cover. Ruled rows and the
    /// printed margin lines that run down the page are left out.
    /// </summary>
    private static double CoverEvidence(ScanImage image, int from, int to)
    {
        int w = image.Width;
        if (to <= from) return 0;
        var rows = new int[to - from];
        var columns = new int[w];
        for (var y = from; y < to; y++)
            for (var x = 0; x < w; x++)
                if (image.Print[y * w + x]) { rows[y - from]++; columns[x]++; }
        // A margin line is print in most rows of its column; its neighbours count too, for a line a few pixels wide.
        var margin = new bool[w];
        for (var x = 0; x < w; x++)
            if (columns[x] > (to - from) * 0.6)
                for (var d = -2; d <= 2; d++) if (x + d >= 0 && x + d < w) margin[x + d] = true;
        long print = 0;
        for (var y = from; y < to; y++)
        {
            if (rows[y - from] >= w * 0.4) continue;
            for (var x = 0; x < w; x++) if (!margin[x] && image.Print[y * w + x]) print++;
        }
        return (double)print / Math.Max(1, (long)(to - from) * w);
    }

    /// <summary>Torn corners, folds and covered areas scan as large black regions.</summary>
    private static bool Damaged(ScanImage image, out string? note)
    {
        int w = image.Width, h = image.Height, band = Math.Max(4, w / 40);
        double Dark(int x0, int y0, int x1, int y1)
        {
            long dark = 0, all = 0;
            for (var y = y0; y < y1; y += 2)
                for (var x = x0; x < x1; x += 2) { all++; if (image.Gray[y * w + x] < 60) dark++; }
            return (double)dark / Math.Max(1, all);
        }
        var edges = new[] { Dark(0, 0, w, band), Dark(0, h - band, w, h), Dark(0, 0, band, h), Dark(w - band, 0, w, h) };
        if (edges.Max() > 0.2) { note = "A dark area runs along the edge of the page: it may be torn, folded or cut off."; return true; }
        if (Dark(band, band, w - band, h - band) > 0.2) { note = "A large dark area covers part of the page."; return true; }
        note = null;
        return false;
    }

    /// <summary>
    /// Difference hash of the page at 16 by 16, kept to compare pages across answer books later.
    /// </summary>
    private static ulong[] Fingerprint(SKBitmap page)
    {
        const int size = 16;
        using var small = page.Resize(new SKImageInfo(size + 1, size), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        var bits = new ulong[size * size / 64];
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var a = small.GetPixel(x, y);
                var b = small.GetPixel(x + 1, y);
                if (a.Red + a.Green + a.Blue > b.Red + b.Green + b.Blue)
                {
                    var i = y * size + x;
                    bits[i / 64] |= 1UL << (i % 64);
                }
            }
        return bits;
    }

    /// <summary>How alike the handwriting of two pages is laid out, 0 to 1. A sheet scanned twice is close to 1.</summary>
    public static double Similarity(float[] a, float[] b)
    {
        double dot = 0, aa = 0, bb = 0;
        for (var i = 0; i < a.Length; i++) { dot += a[i] * b[i]; aa += a[i] * a[i]; bb += b[i] * b[i]; }
        return aa == 0 || bb == 0 ? 0 : dot / Math.Sqrt(aa * bb);
    }

    public static int Distance(ulong[] a, ulong[] b)
    {
        var distance = 0;
        for (var i = 0; i < a.Length; i++) distance += System.Numerics.BitOperations.PopCount(a[i] ^ b[i]);
        return distance;
    }

    public static string Hex(ulong[] bits) => string.Concat(bits.Select(b => b.ToString("x16")));
}
