using GradeX.Application.Common;
using Tesseract;
using PdfPage = UglyToad.PdfPig.Content.Page;
using UglyToad.PdfPig;


namespace GradeX.AI.Documents;

/// <summary>
/// Reads the text a digital PDF already carries, and runs Tesseract OCR on scanned pages and photos. Everything
/// happens on this server.
/// </summary>
public sealed class LocalTextRecognizer : ITextRecognizer
{
    private const int MinimumWords = 15;
    private const double DigitalTextConfidence = 0.99;
    private static readonly string ModelPath = Path.Combine(AppContext.BaseDirectory, "tessdata");

    private readonly record struct Piece(string Text, double Confidence, double Left, double Top, double Bottom);

    public Task<DocumentText> ReadAsync(byte[] content, string contentType, CancellationToken ct) => Task.Run(() => Read(content, contentType, ct), ct);

    private static DocumentText Read(byte[] content, string contentType, CancellationToken ct)
    {
        TesseractEngine? engine = null;
        try
        {
            var pages = new List<TextPage>();
            TextPage Recognize(int page)
            {
                ct.ThrowIfCancellationRequested();
                engine ??= new TesseractEngine(ModelPath, "eng", EngineMode.LstmOnly);
                return new TextPage(page, true, JoinLines(RecognizeLines(engine, DocumentInspector.RenderForRecognition(content, contentType, page))));
            }

            if (contentType != DocumentInspector.Pdf) pages.Add(Recognize(1));
            else
            {
                using var document = PdfDocument.Open(content);
                foreach (var page in document.GetPages())
                    pages.Add(HasReliableText(page) ? new TextPage(page.Number, false, JoinLines(DigitalWords(page))) : Recognize(page.Number));
            }
            var engineName = pages.All(p => p.IsScanned) ? "Tesseract OCR 5 (on this server)"
                : pages.Any(p => p.IsScanned) ? "PDF text and Tesseract OCR 5 (on this server)" : "PDF text (on this server)";
            return new DocumentText(engineName, pages);
        }
        finally { engine?.Dispose(); }
    }

    /// <summary>A scan often carries hidden text of unknown quality, so pages that are mostly a picture are read again.</summary>
    private static bool HasReliableText(PdfPage page)
    {
        var pictures = page.GetImages().Sum(i => i.BoundingBox.Width * i.BoundingBox.Height);
        return pictures < page.Width * page.Height * 0.6 && page.GetWords().Take(MinimumWords).Count() == MinimumWords;
    }

    private static List<Piece> DigitalWords(PdfPage page) => [.. page.GetWords().Select(w =>
    {
        // Measured from the baseline, because a minus sign alone is far flatter than the words beside it.
        var baseline = page.Height - w.Letters[0].StartBaseLine.Y;
        return new Piece(w.Text, DigitalTextConfidence, w.BoundingBox.Left, baseline - Math.Max(w.Letters.Max(l => l.PointSize), 6) * 0.7, baseline);
    })];

    private static List<Piece> RecognizeLines(TesseractEngine engine, byte[] png)
    {
        using var image = Pix.LoadFromMemory(png);
        using var result = engine.Process(image, PageSegMode.Auto);
        using var lines = result.GetIterator();
        var found = new List<Piece>();
        lines.Begin();
        do
        {
            var text = lines.GetText(PageIteratorLevel.TextLine)?.Trim();
            if (string.IsNullOrEmpty(text) || !lines.TryGetBoundingBox(PageIteratorLevel.TextLine, out var box)) continue;
            found.Add(new Piece(text, lines.GetConfidence(PageIteratorLevel.TextLine) / 100.0, box.X1, box.Y1, box.Y2));
        } while (lines.Next(PageIteratorLevel.TextLine));
        return found;
    }

    /// <summary>Puts pieces at the same height on one line, so marks in the right margin join their question.</summary>
    private static List<TextLine> JoinLines(List<Piece> pieces)
    {
        var rows = new List<List<Piece>>();
        foreach (var piece in pieces.OrderBy(p => p.Top + p.Bottom))
        {
            var middle = (piece.Top + piece.Bottom) / 2;
            var row = rows.LastOrDefault();
            if (row is not null && middle < row.Max(p => p.Bottom) - (row[0].Bottom - row[0].Top) * 0.2 && Math.Abs(middle - (row[0].Top + row[0].Bottom) / 2) < (row[0].Bottom - row[0].Top) * 0.7)
                row.Add(piece);
            else rows.Add([piece]);
        }
        return [.. rows.Select(row => new TextLine(string.Join(' ', row.OrderBy(p => p.Left).Select(p => p.Text)), Math.Round(row.Min(p => p.Confidence), 3)))];
    }
}
