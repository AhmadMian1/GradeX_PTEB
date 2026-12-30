using GradeX.Domain.Scanning;
using SkiaSharp;
using Tesseract;

namespace GradeX.AI.Scanning;

/// <summary>
/// Finds the handwriting areas of a PBTE front page from its printed labels ("Name of the Examination", "Date", "Candidate's Name",
/// "Subject with code", "Technology/Trade", "Paper (A or B)", the two signatures). The labels are read by OCR from the green print alone,
/// so the areas follow the form whatever its layout: PBTE prints front pages with and without a name row. A field whose label is not
/// found keeps its place from <see cref="CoverTemplate"/>.
/// </summary>
internal sealed class CoverLabels
{
    private sealed record Word(string Text, SKRectI Box)
    {
        public int Middle => (Box.Top + Box.Bottom) / 2;
        public bool Is(string text) => Clean(Text).Equals(text, StringComparison.OrdinalIgnoreCase);
        public bool Starts(string text) => Clean(Text).StartsWith(text, StringComparison.OrdinalIgnoreCase);
        private static string Clean(string text) => new([.. text.Where(char.IsLetter)]);
    }

    public IReadOnlyDictionary<CoverField, SKRectI> Areas { get; }
    /// <summary>The handwriting area after "Candidate's Name", or null when this front page has no name row.</summary>
    public SKRectI? Name { get; }
    /// <summary>The printed letters of "Paper (A or B)", where a candidate may circle one instead of writing it.</summary>
    public (SKRectI A, SKRectI B)? PaperChoices { get; }
    public bool Found => Areas.Count > 0;

    private CoverLabels(Dictionary<CoverField, SKRectI> areas, SKRectI? name, (SKRectI, SKRectI)? choices) =>
        (Areas, Name, PaperChoices) = (areas, name, choices);

    public static CoverLabels Find(TesseractEngine engine, SKBitmap page)
    {
        var words = PrintedWords(engine, page);
        var areas = new Dictionary<CoverField, SKRectI>();
        SKRectI? name = null;
        (SKRectI, SKRectI)? choices = null;

        // "Name of the Examination": the word that follows "Name" on its line.
        var examination = words.FirstOrDefault(w => w.Is("Examination") && words.Any(n => n.Is("Name") && SameLine(n, w) && n.Box.Right < w.Box.Left));
        if (examination is null) return new CoverLabels(areas, null, null);
        // Height of a capital letter: "Examination" has no descender.
        var cap = Math.Max(12, examination.Box.Height);
        var date = words.FirstOrDefault(w => w.Is("Date") && SameLine(w, examination) && w.Box.Left > examination.Box.Right);
        var lineEnd = date is null ? examination.Box.Right + 30 * cap : date.Box.Right + (date.Box.Right - examination.Box.Right) / 2;

        SKRectI Band(Word label, int left, int right) =>
            new(left, label.Box.Top + cap - (int)(2.2 * cap), right, label.Box.Top + cap + (int)(0.45 * cap));

        areas[CoverField.ExaminationName] = Band(examination, examination.Box.Right + cap / 3, (date?.Box.Left ?? lineEnd) - cap / 3);
        if (date is not null) areas[CoverField.ExamDate] = Band(date, date.Box.Right + cap / 3, lineEnd);

        // Lines below the examination line, on the left half of the form.
        var below = words.Where(w => w.Box.Top > examination.Box.Bottom && w.Box.Left < lineEnd).ToList();
        var candidateName = below.FirstOrDefault(w => w.Is("Name") && below.Any(c => c.Starts("Candidate") && SameLine(c, w) && c.Box.Right < w.Box.Left));
        if (candidateName is not null) name = Band(candidateName, candidateName.Box.Right + cap / 3, lineEnd);

        var code = below.FirstOrDefault(w => w.Is("code") && below.Any(s => s.Is("Subject") && SameLine(s, w)));
        if (code is not null) areas[CoverField.SubjectName] = Band(code, code.Box.Right + cap / 3, lineEnd);

        var paper = below.FirstOrDefault(w => w.Is("Paper"));
        var technology = below.FirstOrDefault(w => w.Starts("Technology"));
        if (technology is not null)
            areas[CoverField.Technology] = Band(technology, technology.Box.Right + cap / 3,
                paper is not null && SameLine(paper, technology) ? paper.Box.Left - cap / 3 : lineEnd);
        if (paper is not null)
        {
            var after = below.Where(w => SameLine(w, paper) && w.Box.Left > paper.Box.Right && w.Box.Left < paper.Box.Right + 8 * cap).OrderBy(w => w.Box.Left).ToList();
            var a = after.FirstOrDefault(w => w.Is("A"));
            var b = after.FirstOrDefault(w => w.Is("B"));
            var labelEnd = (b ?? after.LastOrDefault())?.Box.Right ?? paper.Box.Right + 4 * cap;
            areas[CoverField.PaperType] = Band(paper, labelEnd + cap / 3, labelEnd + 8 * cap);
            if (a is not null && b is not null) choices = (a.Box, b.Box);
        }

        // Right column: "Candidate's Signature" (two lines) and "Sign. Superintendent/ Deputy Superintendent".
        var signature = words.FirstOrDefault(w => w.Is("Signature") && w.Box.Left > lineEnd - 4 * cap
            && words.Any(c => c.Starts("Candidate") && c.Box.Bottom <= w.Box.Top + cap && Math.Abs(c.Box.Left - w.Box.Left) < 4 * cap));
        if (signature is not null)
            areas[CoverField.CandidateSignature] = new SKRectI(signature.Box.Right + cap / 3, signature.Box.Top - (int)(2.5 * cap),
                Math.Min(page.Width - 1, signature.Box.Right + 11 * cap), signature.Box.Bottom + cap / 3);
        var deputy = words.FirstOrDefault(w => w.Is("Deputy") && w.Box.Left > lineEnd - 4 * cap);
        if (deputy is not null)
        {
            var superintendent = words.Where(w => w.Starts("Superintendent") && SameLine(w, deputy)).Select(w => w.Box.Right).DefaultIfEmpty(deputy.Box.Right + 8 * cap).Max();
            areas[CoverField.SuperintendentSignature] = new SKRectI(deputy.Box.Left - 2 * cap, deputy.Box.Top - cap / 2,
                Math.Min(page.Width - 1, superintendent + cap), deputy.Box.Bottom + 2 * cap);
        }
        return new CoverLabels(areas, name, choices);
    }

    private static bool SameLine(Word a, Word b) => Math.Abs(a.Middle - b.Middle) < Math.Max(a.Box.Height, b.Box.Height) * 0.7;

    /// <summary>Words of the green print in the top part of the page, where the labels are.</summary>
    private static List<Word> PrintedWords(TesseractEngine engine, SKBitmap page)
    {
        var height = page.Height * 2 / 5;
        using var print = new SKBitmap(page.Width, height);
        var source = page.Pixels;
        var target = new SKColor[page.Width * height];
        for (var i = 0; i < target.Length; i++) target[i] = ScanImage.IsGreen(source[i]) ? SKColors.Black : SKColors.White;
        print.Pixels = target;

        engine.SetVariable("tessedit_char_whitelist", "");
        using var pix = Pix.LoadFromMemory(ScanImage.Png(print));
        using var result = engine.Process(pix, PageSegMode.SparseText);
        var words = new List<Word>();
        using var iterator = result.GetIterator();
        iterator.Begin();
        do
        {
            var text = iterator.GetText(PageIteratorLevel.Word)?.Trim();
            if (!string.IsNullOrEmpty(text) && iterator.TryGetBoundingBox(PageIteratorLevel.Word, out var box))
                words.Add(new Word(text, new SKRectI(box.X1, box.Y1, box.X2, box.Y2)));
        } while (iterator.Next(PageIteratorLevel.Word));
        return words;
    }
}
