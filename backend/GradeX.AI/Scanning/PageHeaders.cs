using SkiaSharp;
using Tesseract;

namespace GradeX.AI.Scanning;

/// <summary>
/// The header some answer-book pages print above the answers ("Roll No", "Candidate's Name", "Subject", ...). It identifies the
/// candidate, so it is painted over, across the whole width, before a page leaves this server. Found from its printed labels.
/// </summary>
internal static class PageHeaders
{
    /// <summary>Labels are found at about 200 dpi; larger scans are read smaller. A blurred scan may read better at 150 or 240 dpi.</summary>
    private static readonly int[] ReadWidths = [1654, 1240, 1984];
    private static readonly string ModelPath = Path.Combine(AppContext.BaseDirectory, "tessdata");
    private static readonly object Gate = new();
    private static TesseractEngine? engine;

    /// <summary>Where the header ends, in pixels from the top of the page; null when the page has no header of labelled lines.</summary>
    public static int? Bottom(SKBitmap page)
    {
        foreach (var width in ReadWidths)
        {
            if (width > page.Width && width != ReadWidths[0]) continue;
            using var resized = page.Width != width ? ScanImage.Resize(page, width) : null;
            var image = resized ?? page;
            int? bottom;
            lock (Gate)
            {
                engine ??= new TesseractEngine(ModelPath, "eng", EngineMode.LstmOnly);
                bottom = CoverLabels.Find(engine, image).HeaderBottom;
            }
            if (bottom is { } b) return Math.Min(page.Height, (int)Math.Ceiling(b * (double)page.Width / image.Width));
        }
        return null;
    }

    /// <summary>Paints the top of the page white down to <paramref name="bottom"/>.</summary>
    public static void PaintOver(SKBitmap page, int bottom)
    {
        using var canvas = new SKCanvas(page);
        using var white = new SKPaint { Color = SKColors.White };
        canvas.DrawRect(new SKRect(0, 0, page.Width, bottom), white);
    }

    /// <summary>
    /// Paints over the header of a page whose green print looks like a cover. True when the page may leave this server: it does not
    /// look like a cover, or its header was found and painted over and it no longer does. A real front page stays here.
    /// </summary>
    public static bool MakeAnonymous(SKBitmap page)
    {
        if (!PageAnalyzer.Measure(page).LooksLikeCover) return true;
        if (Bottom(page) is not { } bottom) return false;
        PaintOver(page, bottom);
        return !PageAnalyzer.Measure(page).LooksLikeCover;
    }
}
