using GradeX.Domain.Scanning;
using SkiaSharp;

namespace GradeX.AI.Scanning;

/// <summary>
/// Where each field sits on the PBTE answer-book cover. Positions are measured on a 1028 by 1452 reference scan and
/// placed on a real scan by lining up the green print of the form, so scans with other margins and sizes still fit.
/// </summary>
internal static class CoverTemplate
{
    /// <summary>The outer edges of the green print on the reference scan.</summary>
    private static readonly SKRect Print = new(77, 73, 927, 1356);

    public static readonly SKRect Barcode = new(600, 20, 1000, 145);
    public static readonly SKRect BarcodeDigits = new(690, 96, 940, 122);
    public static readonly SKRect RollNumberBoxes = new(613, 175, 927, 222);
    public const int RollNumberDigits = 6;
    /// <summary>The ruled lines under "Start writing here", clear of the candidate's details above them.</summary>
    public static readonly SKRect Writing = new(60, 1032, 945, 1400);

    public static readonly IReadOnlyDictionary<CoverField, SKRect> Fields = new Dictionary<CoverField, SKRect>
    {
        [CoverField.RollNumberInWords] = new(640, 258, 990, 292),
        [CoverField.ExaminationName] = new(305, 248, 502, 282),
        [CoverField.ExamDate] = new(538, 248, 642, 282),
        // Subject name and code share one line on the form.
        [CoverField.SubjectName] = new(246, 292, 642, 326),
        [CoverField.Technology] = new(250, 340, 472, 372),
        [CoverField.PaperType] = new(582, 340, 678, 372),
        [CoverField.CandidateSignature] = new(756, 292, 906, 334),
        [CoverField.SuperintendentSignature] = new(744, 388, 912, 430),
        [CoverField.MarksTable] = new(212, 845, 868, 940),
    };

    /// <summary>The bounds of the green print on a scan, ignoring stray green specks.</summary>
    public static SKRect? FindPrint(ScanImage image)
    {
        var xs = new int[image.Width];
        var ys = new int[image.Height];
        long total = 0;
        for (var y = 0; y < image.Height; y++)
            for (var x = 0; x < image.Width; x++)
                if (image.Print[y * image.Width + x]) { xs[x]++; ys[y]++; total++; }
        if (total < image.Width * image.Height / 200) return null;
        static int Edge(int[] counts, long total, double share, bool fromEnd)
        {
            long seen = 0;
            for (var i = 0; i < counts.Length; i++)
            {
                var index = fromEnd ? counts.Length - 1 - i : i;
                if ((seen += counts[index]) > total * share) return index;
            }
            return fromEnd ? 0 : counts.Length - 1;
        }
        return new SKRect(Edge(xs, total, 0.001, false), Edge(ys, total, 0.001, false), Edge(xs, total, 0.001, true), Edge(ys, total, 0.001, true));
    }

    /// <summary>Places a reference area on a scan whose green print has the given bounds.</summary>
    public static SKRectI Place(SKRect reference, SKRect printOnScan)
    {
        float sx = printOnScan.Width / Print.Width, sy = printOnScan.Height / Print.Height;
        return SKRectI.Round(new SKRect(
            printOnScan.Left + (reference.Left - Print.Left) * sx, printOnScan.Top + (reference.Top - Print.Top) * sy,
            printOnScan.Left + (reference.Right - Print.Left) * sx, printOnScan.Top + (reference.Bottom - Print.Top) * sy));
    }

    /// <summary>For a scan that is just the form: the reference bounds scaled to the image.</summary>
    public static SKRect Assumed(int width, int height) => new(
        Print.Left * width / 1028f, Print.Top * height / 1452f, Print.Right * width / 1028f, Print.Bottom * height / 1452f);
}
