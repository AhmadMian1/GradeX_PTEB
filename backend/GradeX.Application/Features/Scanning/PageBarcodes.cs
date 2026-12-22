using System.Globalization;
using GradeX.Domain.Scanning;

namespace GradeX.Application.Features.Scanning;

/// <summary>The page numbers found in the page barcodes. Without numbers everything is empty and nothing can be said about missing pages.</summary>
public sealed record PageSequence(int? First, int? Last, IReadOnlyList<int> Missing, IReadOnlyList<int> Repeated, bool InOrder);

/// <summary>
/// Ties every inside page to its booklet by the barcode printed on it. The barcode holds the booklet's serial number, and
/// may hold the page number after it. Only such a number lets the system name a missing page.
/// </summary>
public static class PageBarcodes
{
    private const int MaximumPageNumber = 200;

    /// <summary>Whether a page barcode belongs to the booklet, and the page number after the serial, if any.</summary>
    public static (bool Matches, int? Page) Read(string value, string serial)
    {
        var page = BookletVerifier.NormalizeSerial(value);
        var book = BookletVerifier.NormalizeSerial(serial);
        if (page is null || book is null || !page.StartsWith(book, StringComparison.Ordinal)) return (false, null);
        var rest = page[book.Length..];
        if (rest.Length == 0) return (true, null);
        var digits = rest.TrimStart('-', '/', '.', '_', ' ', 'P');
        // At most three digits may follow the serial; anything else is a different, longer serial number.
        return digits.Length is > 0 and <= 3 && digits.All(char.IsAsciiDigit)
            && int.Parse(digits, CultureInfo.InvariantCulture) is > 0 and <= MaximumPageNumber and var number ? (true, number) : (false, null);
    }

    /// <summary>Compares every inside page with the booklet's serial. Pages are checked only when the booklet prints barcodes on them.</summary>
    public static PageSequence Check(AnswerBook book)
    {
        var printed = book.BarcodeSerial is not null && book.Pages.Any(p => !p.IsCover && p.BarcodeValue is not null);
        foreach (var page in book.Pages)
        {
            (page.BarcodeStatus, page.BarcodePageNumber) = (PageBarcodeStatus.NotChecked, null);
            if (!printed || page.IsCover) continue;
            if (page.BarcodeValue is null) { page.BarcodeStatus = PageBarcodeStatus.Unreadable; continue; }
            var (matches, number) = Read(page.BarcodeValue, book.BarcodeSerial!);
            (page.BarcodeStatus, page.BarcodePageNumber) = (matches ? PageBarcodeStatus.Matched : PageBarcodeStatus.OtherBook, number);
        }
        return Sequence(book);
    }

    public static PageSequence Sequence(AnswerBook book)
    {
        // A page settled as a second scan of another page repeats its number without being a surprise.
        var numbers = book.Pages.Where(p => p.BarcodePageNumber is not null && p.Classification != PageClassification.SuspectedDuplicate)
            .OrderBy(p => p.ScanSequence).Select(p => p.BarcodePageNumber!.Value).ToList();
        // A page whose barcode could not be read may be the one that seems to be missing.
        if (numbers.Count == 0 || book.Pages.Any(p => p.BarcodeStatus == PageBarcodeStatus.Unreadable)) return new PageSequence(null, null, [], [], true);
        int first = Math.Min(numbers.Min(), 2), last = numbers.Max();
        return new PageSequence(first, last, [.. Enumerable.Range(first, last - first + 1).Except(numbers)],
            [.. numbers.GroupBy(n => n).Where(g => g.Count() > 1).Select(g => g.Key)], numbers.SequenceEqual(numbers.Order()));
    }

    public static IEnumerable<Problem> Problems(AnswerBook book, PageSequence sequence)
    {
        foreach (var page in book.Pages.OrderBy(p => p.ScanSequence))
            if (page.BarcodeStatus == PageBarcodeStatus.OtherBook)
                yield return new Problem(ExceptionType.PageFromOtherBook, ExceptionSeverity.Critical,
                    $"Page {page.ScanSequence} carries barcode {page.BarcodeValue}, not the booklet's {book.BarcodeSerial}.", Expected: book.BarcodeSerial, Found: page.BarcodeValue, PageId: page.Id);
            else if (page.BarcodeStatus == PageBarcodeStatus.Unreadable)
                yield return new Problem(ExceptionType.PageBarcodeUnreadable, ExceptionSeverity.Warning,
                    $"The barcode on page {page.ScanSequence} could not be read, so it is not certain that the page belongs to this booklet.", Expected: book.BarcodeSerial, PageId: page.Id);
        if (sequence.Missing.Count > 0)
            yield return new Problem(ExceptionType.IncompleteBooklet, ExceptionSeverity.Critical,
                $"The page barcodes show that {Describe(sequence.Missing)} missing.", Found: string.Join(", ", sequence.Missing));
        if (sequence.Repeated.Count > 0 || !sequence.InOrder)
            yield return new Problem(ExceptionType.PageOrder, ExceptionSeverity.Warning, sequence.Repeated.Count > 0
                ? $"Page number {string.Join(", ", sequence.Repeated)} appears more than once in the page barcodes." : "The page barcodes are not in order: the pages were scanned out of order.",
                Found: sequence.Repeated.Count > 0 ? $"repeated {string.Join(", ", sequence.Repeated)}" : "out of order");
    }

    /// <summary>"page 4 is" or "pages 4, 5 are".</summary>
    public static string Describe(IReadOnlyList<int> pages) => pages.Count == 1 ? $"page {pages[0]} is" : $"pages {string.Join(", ", pages)} are";
}
