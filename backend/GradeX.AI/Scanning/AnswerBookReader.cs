using GradeX.AI.Documents;
using GradeX.Application.Common;
using GradeX.Domain.Scanning;
using PDFtoImage;
using SkiaSharp;
using Tesseract;

namespace GradeX.AI.Scanning;

/// <summary>
/// Reads scanned answer books on this server: ZXing for the barcode, Tesseract for the cover, and pixel measures for the
/// pages. Nothing is sent anywhere.
/// </summary>
public sealed class AnswerBookReader : IAnswerBookReader
{
    public const int PageLimit = 64;
    private const int ThumbnailWidth = 240;
    /// <summary>Two written pages laid out this alike look like one sheet scanned twice. Different pages score below 0.9.</summary>
    private const double DuplicateSimilarity = 0.94;
    private static readonly string ModelPath = Path.Combine(AppContext.BaseDirectory, "tessdata");

    public int MaximumPages => PageLimit;

    public const int PileLimit = 400;

    public DocumentInfo Inspect(byte[] content) => DocumentInspector.Inspect(content, PageLimit, "An answer book");

    public DocumentInfo InspectPile(byte[] content) => DocumentInspector.Inspect(content, PileLimit, "A file of scanned pages");

    public Task<AnswerBookReading> ReadAsync(IReadOnlyList<ScanPageSource> pages, CancellationToken ct, int? cover = null) => Task.Run(() => Read(pages, ct, cover), ct);

    public Task<IReadOnlyList<string?>> ReadPageBarcodesAsync(IReadOnlyList<ScanPageSource> pages, CancellationToken ct) => Task.Run(() =>
    {
        var values = new string?[pages.Count];
        for (var i = 0; i < pages.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            using (var page = Render(pages[i], 150, PageAnalyzer.Width)) values[i] = PageBarcode(page);
            if (values[i] is not null) continue;
            using var sharp = Render(pages[i], 300, 2480);
            values[i] = PageBarcode(sharp);
        }
        return (IReadOnlyList<string?>)values;
    }, ct);

    private static AnswerBookReading Read(IReadOnlyList<ScanPageSource> pages, CancellationToken ct, int? knownCover)
    {
        var measures = new List<(PageMeasure Measure, byte[] Thumbnail)>();
        var pageBarcodes = new string?[pages.Count];
        foreach (var source in pages)
        {
            ct.ThrowIfCancellationRequested();
            using var page = Render(source, 150, PageAnalyzer.Width);
            using var thumbnail = ScanImage.Resize(page, ThumbnailWidth);
            measures.Add((PageAnalyzer.Measure(page), ScanImage.Jpeg(thumbnail, 70)));
            pageBarcodes[measures.Count - 1] = PageBarcode(page);
            if (pageBarcodes[measures.Count - 1] is not null && !measures[^1].Measure.LooksLikeCover) measures[^1] = (MeasureWriting(page), measures[^1].Thumbnail);
        }
        // Only the first page that looks like a cover is the cover: a sideways inside page can look like one as well.
        var coverIndex = knownCover is { } known && known >= 1 && known <= measures.Count ? known - 1 : measures.FindIndex(m => m.Measure.LooksLikeCover);
        if (coverIndex >= 0) pageBarcodes[coverIndex] = null;
        // Where the booklet prints barcodes on its pages, one that was not found is looked for again at a higher resolution.
        if (pageBarcodes.Any(b => b is not null))
            for (var i = 0; i < pages.Count; i++)
            {
                if (pageBarcodes[i] is not null || i == coverIndex) continue;
                ct.ThrowIfCancellationRequested();
                using var page = Render(pages[i], 300, 2480);
                pageBarcodes[i] = PageBarcode(page);
                if (pageBarcodes[i] is not null) measures[i] = (MeasureWriting(page), measures[i].Thumbnail);
            }

        var duplicates = new int?[measures.Count];
        for (var i = 0; i < measures.Count; i++)
        {
            if (measures[i].Measure.Content == PageContent.Blank) continue;
            for (var j = 0; j < i && duplicates[i] is null; j++)
                if (measures[j].Measure.Content != PageContent.Blank && duplicates[j] is null
                    && PageAnalyzer.Similarity(measures[i].Measure.Layout, measures[j].Measure.Layout) >= DuplicateSimilarity)
                    duplicates[i] = j + 1;
        }

        BarcodeReading barcode;
        List<CoverFieldReading> cover = [];
        NameReading? name = null;
        using (var engine = new TesseractEngine(ModelPath, "eng", EngineMode.LstmOnly))
        {
            ct.ThrowIfCancellationRequested();
            (barcode, cover, name) = coverIndex >= 0 ? ReadCover(pages[coverIndex], coverIndex + 1, measures[coverIndex].Measure.RotationDegrees, engine)
                : (FindBarcodeAnywhere(pages, ct), [], null);
        }

        var readings = measures.Select((m, i) => new PageReading(i + 1, m.Measure.Content, m.Measure.Confidence, m.Measure.InkCoverage,
            m.Measure.Sharpness, m.Measure.Contrast, m.Measure.Readability, m.Measure.RotationDegrees, m.Measure.IsDamaged,
            PageAnalyzer.Hex(m.Measure.Fingerprint), duplicates[i], i == coverIndex,
            duplicates[i] is { } of ? Join(m.Measure.Note, $"Looks identical to page {of}: the sheet may have been scanned twice.") : m.Measure.Note,
            m.Thumbnail, pageBarcodes[i])).ToList();
        return new AnswerBookReading("ZXing barcode, Tesseract OCR 5 and page analysis (on this server)", readings, barcode,
            coverIndex >= 0 ? coverIndex + 1 : null, cover, name);
    }

    /// <summary>Measures an inside page without its barcode, which is print and not the student's writing.</summary>
    private static PageMeasure MeasureWriting(SKBitmap page)
    {
        using var clean = AnonymousPageRenderer.WithoutBarcodes(page, out _);
        if (page.Width <= PageAnalyzer.Width * 1.5) return PageAnalyzer.Measure(clean);
        using var small = ScanImage.Resize(clean, PageAnalyzer.Width);
        return PageAnalyzer.Measure(small);
    }

    /// <summary>The barcode of an inside page. Two different ones on a page cannot be trusted.</summary>
    private static string? PageBarcode(SKBitmap page)
    {
        var values = BarcodeScanner.FindOnPage(page).Select(b => b.Value).Distinct().ToList();
        return values.Count == 1 ? values[0] : null;
    }

    private static (BarcodeReading, List<CoverFieldReading>, NameReading) ReadCover(ScanPageSource source, int sequence, int rotation, TesseractEngine engine)
    {
        using var rendered = Render(source, 300, 2480);
        using var turned = rotation == 0 ? null : ScanImage.Upright(rendered, (360 - rotation) % 360);
        var page = turned ?? rendered;
        var reader = new CoverReader(engine);
        var (fields, printed, printedConfidence) = reader.Read(page, out var name);

        var print = CoverTemplate.FindPrint(new ScanImage(page)) ?? CoverTemplate.Assumed(page.Width, page.Height);
        var area = CoverTemplate.Place(CoverTemplate.Barcode, print);
        var found = BarcodeScanner.Find(page, area);
        if (found.Count == 0) found = BarcodeScanner.Find(page, new SKRectI(0, 0, page.Width, page.Height / 3));
        // The number printed right under the decoded bars is a better read than the reference position when the two differ.
        if (found.Select(f => f.Value).Distinct().Count() == 1 && (printed is null || !Normalize(printed).Contains(Normalize(found[0].Value), StringComparison.Ordinal))
            && reader.ReadUnderBarcode(page, found[0].Area, found[0].Line) is ({ } under, var underConfidence)
            && (printed is null || Normalize(under).Contains(Normalize(found[0].Value), StringComparison.Ordinal)))
            (printed, printedConfidence) = (under, underConfidence);
        var barcode = Judge(found, printed, printedConfidence, sequence, page, area) with { Printed = printed, PrintedConfidence = printedConfidence };
        fields.Insert(0, new CoverFieldReading(CoverField.BarcodeSerial, barcode.Value, barcode.Confidence, barcode.Evidence, barcode.Image));
        return (barcode, fields, name);
    }

    /// <summary>Weighs the decoded barcode against the number printed under it.</summary>
    private static BarcodeReading Judge(IReadOnlyList<BarcodeFound> found, string? printed, double printedConfidence, int sequence, SKBitmap page, SKRectI area)
    {
        var values = found.Select(f => f.Value).Distinct().ToList();
        var image = Crop(page, found.Count > 0 ? Union(found.Select(f => f.Area), area) : area);
        if (values.Count > 1)
            return new BarcodeReading(null, 0, null, sequence, image, $"{values.Count} different barcodes are on the cover ({string.Join(", ", values)}).");
        if (values.Count == 1)
        {
            var bar = found[0];
            if (printed is null)
                return new BarcodeReading(bar.Value, 0.9, bar.Format, sequence, image, $"Barcode read ({bar.Format}); the number printed under it could not be read to confirm it.");
            // The decoded value carries its own check digit; stray marks read beside the printed number do not make it disagree.
            return Normalize(printed).Contains(Normalize(bar.Value), StringComparison.Ordinal)
                ? new BarcodeReading(bar.Value, 0.99, bar.Format, sequence, image, $"Barcode read ({bar.Format}) and the number printed under it agree.")
                : new BarcodeReading(bar.Value, 0.6, bar.Format, sequence, image, $"Barcode read as {bar.Value} ({bar.Format}) but the number under it looks like {printed}.");
        }
        return printed is null
            ? new BarcodeReading(null, 0, null, sequence, image, "No barcode could be read on the cover.")
            : new BarcodeReading(printed, Math.Min(printedConfidence, 0.7), null, sequence, image, $"The barcode could not be read; the number printed under it looks like {printed}.");
    }

    /// <summary>When no page looks like the cover, the barcode may still be on a page scanned out of order or turned.</summary>
    private static BarcodeReading FindBarcodeAnywhere(IReadOnlyList<ScanPageSource> pages, CancellationToken ct)
    {
        for (var i = 0; i < pages.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            using var page = Render(pages[i], 200, 1654);
            var found = BarcodeScanner.Find(page, new SKRectI(0, 0, page.Width, page.Height));
            if (found.Count == 0) continue;
            var values = found.Select(f => f.Value).Distinct().ToList();
            var image = Crop(page, found[0].Area);
            return values.Count == 1
                ? new BarcodeReading(values[0], 0.8, found[0].Format, i + 1, image, $"Barcode read ({found[0].Format}) on page {i + 1}, but no page looks like the cover.")
                : new BarcodeReading(null, 0, null, i + 1, image, $"{values.Count} different barcodes are on page {i + 1}.");
        }
        return new BarcodeReading(null, 0, null, null, null, "No page looks like the cover and no barcode was found.");
    }

    /// <summary>Renders a page at the given resolution; photos are scaled to the same width so measures compare.</summary>
    internal static SKBitmap Render(ScanPageSource source, int dpi, int width)
    {
        var bitmap = DocumentInspector.Load(source.Content, source.ContentType, source.Page, new RenderOptions(Dpi: dpi));
        var side = Math.Min(bitmap.Width, bitmap.Height);
        var target = bitmap.Width > bitmap.Height ? width * bitmap.Width / bitmap.Height : width;
        if (source.ContentType == DocumentInspector.Pdf || Math.Abs(bitmap.Width - target) < 8 || side < 100) return bitmap;
        using (bitmap) return ScanImage.Resize(bitmap, target);
    }

    private static byte[] Crop(SKBitmap page, SKRectI area)
    {
        using var crop = ScanImage.Crop(page, area);
        return ScanImage.Png(crop);
    }

    private static SKRectI Union(IEnumerable<SKRectI> areas, SKRectI within)
    {
        var all = areas.ToList();
        var union = new SKRectI(all.Min(a => a.Left), all.Min(a => a.Top), all.Max(a => a.Right), all.Max(a => a.Bottom));
        return SKRectI.Intersect(SKRectI.Inflate(union, 10, 10), SKRectI.Inflate(within, 40, 40));
    }

    private static string Normalize(string value) => new([.. value.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant)]);

    private static string? Join(string? first, string second) => first is null ? second : $"{first} {second}";
}
