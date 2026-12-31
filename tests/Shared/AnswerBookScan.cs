using SkiaSharp;
using ZXing;
using ZXing.Common;

namespace GradeX.Tests.Shared;

/// <summary>What to write on a simulated answer book. Null leaves a cover field empty.</summary>
public sealed record AnswerBookContent(
    string Barcode = "123456789",
    string? RollNumber = "241056",
    string? RollNumberInWords = "Two Four One Zero Five Six",
    string? ExaminationName = "DAE Annual 2026",
    string? ExamDate = "15-06-2026",
    string? SubjectWithCode = "Applied Mathematics MATH-113",
    string? Technology = "Civil",
    string? PaperType = "A",
    bool CandidateSigned = true,
    bool SuperintendentSigned = true,
    int WrittenInsidePages = 4,
    int BlankInsidePages = 5,
    /// <summary>Inside page numbers (from 1) to repeat right after themselves, as a rescanned sheet would be.</summary>
    int[]? DuplicatePages = null,
    /// <summary>Inside page numbers to scan sideways.</summary>
    int[]? SidewaysPages = null,
    /// <summary>Inside page numbers with a torn, dark corner.</summary>
    int[]? DamagedPages = null,
    /// <summary>Inside page numbers written in very faint, blurred ink.</summary>
    int[]? FaintPages = null,
    /// <summary>Inside page numbers with only a stray mark, neither clearly blank nor written.</summary>
    int[]? MarkedPages = null,
    bool PrintBarcode = true,
    /// <summary>Prints on each inside page (from 1) the barcode this returns; null leaves the page without one.</summary>
    Func<int, string?>? PageBarcode = null,
    /// <summary>Inside page numbers torn out before scanning.</summary>
    int[]? RemovedPages = null);

/// <summary>
/// Makes scans that look like a filled-in PBTE answer book, for tests and samples. The cover is the PBTE answer-book
/// cover supplied with the requirements, marked as a sample; the handwriting is a script font.
/// </summary>
public static class AnswerBookScan
{
    /// <summary>Points of an A4 page, and the scan resolution of the images inside.</summary>
    private const float PageWidth = 595, PageHeight = 842;
    private const int ImageWidth = 1240, ImageHeight = 1754; // 150 dpi
    private static readonly SKColor Ink = new(20, 40, 140), Rule = new(34, 139, 60);
    private static readonly string CoverPath = Path.Combine(AppContext.BaseDirectory, "Shared", "pbte-answer-book-cover.jpg");

    private static readonly string[] Answers =
    [
        "Q.1 A quadratic equation is an equation of the form ax2 + bx + c = 0",
        "where a is not zero. Its roots are found by factorising or by the formula.",
        "Q.2 The general term of an arithmetic progression is a + (n - 1)d",
        "Q.3 The binomial theorem gives the expansion of (a + b) to the power n.",
        "Q.4 A unit vector has magnitude one and shows only a direction.",
        "Q.6 Sum of 20 terms of 3, 7, 11 = n/2 (2a + (n-1)d) = 10 (6 + 76) = 820",
        "Q.8 x2 - 7x + 12 = 0 so (x - 3)(x - 4) = 0 and x = 3 or x = 4",
        "Q.13 (a) Completing the square gives the quadratic formula.",
    ];

    /// <summary>A PDF with the cover followed by the inside pages, each a scanned image.</summary>
    public static byte[] Pdf(AnswerBookContent content) => Pdf(Pages(content));

    /// <summary>Step 1: the first pages of several books, one per page, as a sheet feeder would scan a stack of covers.</summary>
    public static byte[] FirstPagesPdf(params AnswerBookContent[] books) => Pdf(books.Select(Cover));

    /// <summary>Step 2: the inside pages of several books in one file, in the order given by pick (book index, inside page from 1).</summary>
    public static byte[] AnswerPagesPdf(AnswerBookContent[] books, IEnumerable<(int Book, int Page)> pick) =>
        Pdf(pick.Select(p => Pages(books[p.Book]).Skip(p.Page).First()));

    private static byte[] Pdf(IEnumerable<SKBitmap> pages)
    {
        using var stream = new MemoryStream();
        using (var document = SKDocument.CreatePdf(stream))
        {
            foreach (var page in pages)
                using (page)
                {
                    var landscape = page.Width > page.Height;
                    var canvas = document.BeginPage(landscape ? PageHeight : PageWidth, landscape ? PageWidth : PageHeight);
                    using var image = SKImage.FromBitmap(page);
                    using var jpeg = image.Encode(SKEncodedImageFormat.Jpeg, 85);
                    using var scanned = SKImage.FromEncodedData(jpeg);
                    canvas.DrawImage(scanned, new SKRect(0, 0, landscape ? PageHeight : PageWidth, landscape ? PageWidth : PageHeight), new SKSamplingOptions(SKCubicResampler.Mitchell));
                    document.EndPage();
                }
            document.Close();
        }
        return stream.ToArray();
    }

    /// <summary>The cover alone as a JPG, as a phone or flatbed scan of one sheet would be.</summary>
    public static byte[] CoverJpeg(AnswerBookContent content)
    {
        using var cover = Cover(content);
        using var image = SKImage.FromBitmap(cover);
        return image.Encode(SKEncodedImageFormat.Jpeg, 90).ToArray();
    }

    /// <summary>
    /// An answer-book page with its own header instead of the PBTE front page: green labels in two columns ("Roll No",
    /// "Candidate's Name", "Technology / Trade", "Subject", "Date", "Paper"), each followed by handwriting on a line.
    /// </summary>
    public static byte[] HeaderPageJpeg(string barcode = "123456789", string roll = "482915", string name = "Muhammad Ali",
        string technology = "Information Technology", string subject = "Computer Applications (CIT-214)", string date = "15-05-2027", string paper = "A")
    {
        using var page = new SKBitmap(ImageWidth, ImageHeight);
        using (var canvas = new SKCanvas(page))
        {
            canvas.Clear(SKColors.White);
            DrawBarcode(canvas, barcode, new SKRect(880, 30, 1180, 90), new SKRect(880, 92, 1180, 116));
            using var green = new SKPaint { Color = new SKColor(30, 110, 70), IsAntialias = true };
            using var title = new SKFont(SKTypeface.FromFamilyName("Arial", SKFontStyle.Bold), 34);
            using var label = new SKFont(SKTypeface.FromFamilyName("Arial", SKFontStyle.Bold), 22);
            canvas.DrawText("PUNJAB BOARD OF TECHNICAL EDUCATION, LAHORE", ImageWidth / 2f, 160, SKTextAlign.Center, title, green);
            canvas.DrawText("ANSWER BOOK - PAGE 2", ImageWidth / 2f, 200, SKTextAlign.Center, label, green);
            using var line = new SKPaint { Color = new SKColor(30, 110, 70), StrokeWidth = 1.5f };
            using var hand = Handwriting(26, "Segoe Print");
            void Row(string text, float x, float y, string value, float valueX, float end)
            {
                canvas.DrawText(text, x, y, SKTextAlign.Left, label, green);
                canvas.DrawLine(valueX - 6, y + 6, end, y + 6, line);
                canvas.DrawText(value, valueX, y - 2, SKTextAlign.Left, hand.Font, hand.Paint);
            }
            Row("Roll No:", 70, 270, roll, 175, 560);
            Row("Candidate's Name:", 630, 270, name, 850, 1170);
            Row("Technology / Trade:", 70, 335, technology, 300, 600);
            Row("Subject:", 630, 335, subject, 740, 1170);
            Row("Date:", 70, 400, date, 145, 560);
            Row("Paper:", 630, 400, paper, 720, 1170);
            canvas.DrawLine(40, 440, ImageWidth - 40, 440, line);
            using var mark = new SKPaint { Color = new SKColor(200, 30, 30, 140) };
            using var markFont = new SKFont(SKTypeface.Default, 30);
            canvas.DrawText("SAMPLE FOR TESTING. NOT AN OFFICIAL ANSWER BOOK.", 90, 1700, SKTextAlign.Left, markFont, mark);
        }
        using var image = SKImage.FromBitmap(page);
        return image.Encode(SKEncodedImageFormat.Jpeg, 90).ToArray();
    }

    private static IEnumerable<SKBitmap> Pages(AnswerBookContent content)
    {
        yield return Cover(content);
        var inside = content.WrittenInsidePages + content.BlankInsidePages;
        for (var n = 1; n <= inside; n++)
        {
            if (content.RemovedPages?.Contains(n) == true) continue;
            var page = Inside(n <= content.WrittenInsidePages ? n : 0, n, faint: content.FaintPages?.Contains(n) == true);
            if (content.PageBarcode?.Invoke(n) is { } code)
                using (var canvas = new SKCanvas(page))
                using (var white = new SKPaint { Color = SKColors.White })
                {
                    canvas.DrawRect(820, 14, 350, 100, white);
                    DrawBarcode(canvas, code, new SKRect(840, 22, 1150, 78), new SKRect(840, 80, 1150, 104));
                }
            if (content.DamagedPages?.Contains(n) == true) Tear(page);
            if (content.MarkedPages?.Contains(n) == true) Mark(page);
            if (content.SidewaysPages?.Contains(n) == true) page = Turn(page);
            yield return page;
            if (content.DuplicatePages?.Contains(n) == true) yield return Inside(n <= content.WrittenInsidePages ? n : 0, n, rescan: true);
        }
    }

    private static SKBitmap Cover(AnswerBookContent c)
    {
        var page = new SKBitmap(ImageWidth, ImageHeight);
        using var canvas = new SKCanvas(page);
        canvas.Clear(SKColors.White);
        using (var template = SKBitmap.Decode(CoverPath))
            canvas.DrawBitmap(template, new SKRect(0, 0, ImageWidth, ImageHeight), new SKSamplingOptions(SKCubicResampler.Mitchell));
        // Template coordinates are those of the 1028 x 1452 reference image.
        float sx = ImageWidth / 1028f, sy = ImageHeight / 1452f;
        SKRect At(float l, float t, float r, float b) => new(l * sx, t * sy, r * sx, b * sy);

        using (var white = new SKPaint { Color = SKColors.White })
            canvas.DrawRect(At(690, 30, 940, 118), white);
        if (c.PrintBarcode) DrawBarcode(canvas, c.Barcode, At(700, 38, 928, 98), At(700, 98, 928, 116));

        using var hand = Handwriting(28 * sy, "Segoe Print");
        if (c.RollNumber is { } roll)
            for (var i = 0; i < roll.Length && i < 6; i++)
                canvas.DrawText(roll[i].ToString(), (632 + i * 52) * sx, 212 * sy, SKTextAlign.Left, hand.Font, hand.Paint);
        using var small = Handwriting(17 * sy);
        void Write(string? text, float x, float y) { if (text is not null) canvas.DrawText(text, x * sx, y * sy, SKTextAlign.Left, small.Font, small.Paint); }
        Write(c.RollNumberInWords, 650, 283);
        Write(c.ExaminationName, 312, 272);
        Write(c.ExamDate, 545, 272);
        Write(c.SubjectWithCode, 256, 316);
        Write(c.Technology, 256, 362);
        Write(c.PaperType, 600, 360);
        if (c.CandidateSigned) Scribble(canvas, At(770, 300, 890, 326), 3);
        if (c.SuperintendentSigned) Scribble(canvas, At(752, 400, 900, 428), 4);

        using var mark = new SKPaint { Color = new SKColor(200, 30, 30, 140) };
        using var markFont = new SKFont(SKTypeface.Default, 26 * sy);
        canvas.DrawText("SAMPLE FOR TESTING. NOT AN OFFICIAL ANSWER BOOK.", 70 * sx, 1430 * sy, SKTextAlign.Left, markFont, mark);
        return page;
    }

    private static SKBitmap Inside(int written, int number, bool rescan = false, bool faint = false)
    {
        var page = new SKBitmap(ImageWidth, ImageHeight);
        using var canvas = new SKCanvas(page);
        canvas.Clear(SKColors.White);
        using var rule = new SKPaint { Color = Rule, StrokeWidth = 2, IsAntialias = true };
        canvas.DrawLine(140, 60, 140, ImageHeight - 60, rule);
        for (var y = 160f; y < ImageHeight - 80; y += 58) canvas.DrawLine(80, y, ImageWidth - 80, y, rule);
        if (written > 0)
        {
            using var hand = Handwriting(30);
            if (faint) hand.Paint.Color = new SKColor(178, 180, 196);
            var lines = 14 + written % 3 * 4;
            for (var i = 0; i < lines; i++)
                canvas.DrawText(Answers[(i + written * 3) % Answers.Length], 160, 150 + i * 58, SKTextAlign.Left, hand.Font, hand.Paint);
        }
        // A rescanned sheet is the same sheet again, slightly shifted.
        if (rescan) { using var copy = page.Copy(); canvas.Clear(SKColors.White); canvas.DrawBitmap(copy, 3, 2, new SKSamplingOptions(SKFilterMode.Nearest)); }
        Speckle(page, number * 7919 + (rescan ? 1 : 0));
        if (!faint) return page;
        using var blurred = new SKBitmap(page.Width, page.Height);
        using (var canvas2 = new SKCanvas(blurred))
        using (var blur = new SKPaint { ImageFilter = SKImageFilter.CreateBlur(3, 3) })
        {
            canvas2.Clear(SKColors.White);
            using var image = SKImage.FromBitmap(page);
            canvas2.DrawImage(image, 0, 0, new SKSamplingOptions(SKFilterMode.Linear), blur);
        }
        blurred.CopyTo(page);
        return page;
    }

    /// <summary>A torn-off corner scans as a black triangle.</summary>
    private static void Tear(SKBitmap page)
    {
        using var canvas = new SKCanvas(page);
        using var black = new SKPaint { Color = new SKColor(15, 15, 15) };
        var builder = new SKPathBuilder();
        builder.MoveTo(page.Width, 0);
        builder.LineTo(page.Width, page.Height * 0.45f);
        builder.LineTo(page.Width * 0.55f, 0);
        builder.Close();
        using var path = builder.Detach();
        canvas.DrawPath(path, black);
        canvas.DrawRect(page.Width - 40, 0, 40, page.Height, black);
    }

    /// <summary>A short stroke, as a pen slipping onto a blank page leaves.</summary>
    private static void Mark(SKBitmap page)
    {
        using var canvas = new SKCanvas(page);
        using var pen = new SKPaint { Color = Ink, StrokeWidth = 3, IsAntialias = true, IsStroke = true };
        canvas.DrawLine(500, 800, 620, 840, pen);
        canvas.DrawLine(640, 900, 700, 960, pen);
    }

    private static void DrawBarcode(SKCanvas canvas, string serial, SKRect bars, SKRect caption)
    {
        var matrix = new MultiFormatWriter().encode(serial, BarcodeFormat.CODE_128, 0, 0, new Dictionary<EncodeHintType, object> { [EncodeHintType.MARGIN] = 0 });
        var module = bars.Width / matrix.Width;
        using var black = new SKPaint { Color = SKColors.Black };
        for (var x = 0; x < matrix.Width; x++)
            if (matrix[x, 0]) canvas.DrawRect(bars.Left + x * module, bars.Top, module, bars.Height, black);
        using var font = new SKFont(SKTypeface.FromFamilyName("Arial"), caption.Height * 0.95f);
        canvas.DrawText(serial, caption.MidX, caption.Bottom - 2, SKTextAlign.Center, font, black);
    }

    private static Pen Handwriting(float size, string font = "Ink Free") => new(size, font);

    private sealed class Pen(float size, string font) : IDisposable
    {
        public SKFont Font { get; } = new(SKTypeface.FromFamilyName(font) ?? SKTypeface.Default, size);
        public SKPaint Paint { get; } = new() { Color = Ink, IsAntialias = true };
        public void Dispose() { Font.Dispose(); Paint.Dispose(); }
    }

    private static void Scribble(SKCanvas canvas, SKRect area, int seed)
    {
        var random = new Random(seed);
        using var pen = new SKPaint { Color = Ink, StrokeWidth = 2.5f, IsStroke = true, IsAntialias = true };
        var builder = new SKPathBuilder();
        builder.MoveTo(area.Left, area.MidY);
        for (var x = area.Left; x < area.Right; x += 9)
            builder.LineTo(x, area.Top + (float)random.NextDouble() * area.Height);
        using var path = builder.Detach();
        canvas.DrawPath(path, pen);
    }

    /// <summary>Dust and sensor noise, so no two scans are identical.</summary>
    private static void Speckle(SKBitmap page, int seed)
    {
        var random = new Random(seed);
        for (var i = 0; i < 400; i++)
        {
            int x = random.Next(page.Width), y = random.Next(page.Height);
            var shade = (byte)random.Next(170, 235);
            page.SetPixel(x, y, new SKColor(shade, shade, shade));
        }
    }

    private static SKBitmap Turn(SKBitmap page)
    {
        var turned = new SKBitmap(page.Height, page.Width);
        using (page)
        using (var canvas = new SKCanvas(turned))
        {
            canvas.Translate(turned.Width, 0);
            canvas.RotateDegrees(90);
            canvas.DrawBitmap(page, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest));
        }
        return turned;
    }
}

