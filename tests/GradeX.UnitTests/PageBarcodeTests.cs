using GradeX.AI.Scanning;
using GradeX.Application.Common;
using GradeX.Application.Features.Scanning;
using GradeX.Domain.Scanning;
using GradeX.Tests.Shared;
using SkiaSharp;

namespace GradeX.UnitTests;

public class PageBarcodeTests
{
    private const string Serial = "123456789";

    [Theory]
    [InlineData("123456789", true, null)]
    [InlineData("123456789-04", true, 4)]
    [InlineData("123456789/12", true, 12)]
    [InlineData("12345678907", true, 7)]
    [InlineData("123456789-P3", true, 3)]
    [InlineData("987654321-04", false, null)]
    [InlineData("1234567891234", false, null)]
    [InlineData("123456789-00", false, null)]
    [InlineData("123456789ABC", false, null)]
    public void Page_barcode_belongs_to_the_booklet_when_it_starts_with_its_serial(string value, bool matches, int? page) =>
        Assert.Equal((matches, page), PageBarcodes.Read(value, Serial));

    private static AnswerBook Book(params string?[] inside)
    {
        var book = new AnswerBook { Code = "AB-1", BarcodeSerial = Serial };
        book.Pages.Add(Page(1, null, true));
        for (var i = 0; i < inside.Length; i++) book.Pages.Add(Page(i + 2, inside[i], false));
        return book;
        static AnswerBookPage Page(int sequence, string? barcode, bool cover) =>
            new() { Id = sequence, ScanSequence = sequence, Fingerprint = "0", BarcodeValue = barcode, IsCover = cover, Classification = PageClassification.Written };
    }

    private static List<ExceptionType> Types(AnswerBook book) => [.. PageBarcodes.Problems(book, PageBarcodes.Check(book)).Select(p => p.Type)];

    [Fact]
    public void A_gap_in_the_numbers_names_the_missing_page()
    {
        var book = Book($"{Serial}-02", $"{Serial}-03", $"{Serial}-05");
        Assert.Equal([4], PageBarcodes.Check(book).Missing);
        Assert.Equal([ExceptionType.IncompleteBooklet], Types(book));
        BookletVerifier.Recount(book);
        Assert.Equal(InventoryStatus.Uncertain, book.InventoryStatus);
        Assert.Contains("page 4 is missing", book.InventoryNote);
    }

    [Fact]
    public void Without_page_numbers_no_missing_page_is_ever_claimed()
    {
        var book = Book(Serial, Serial, Serial);
        Assert.Empty(Types(book));
        Assert.Empty(PageBarcodes.Check(book).Missing);
        BookletVerifier.Recount(book);
        Assert.Contains("cannot be named", book.InventoryNote);
        Assert.Empty(Types(Book(null, null)));
    }

    [Fact]
    public void An_unreadable_barcode_is_asked_about_instead_of_being_called_missing() =>
        Assert.Equal([ExceptionType.PageBarcodeUnreadable], Types(Book($"{Serial}-02", null, $"{Serial}-04")));

    [Fact]
    public void Pages_of_another_booklet_repeated_and_out_of_order_pages_are_found()
    {
        var foreign = Book($"{Serial}-02", "555555555-03", $"{Serial}-03");
        Assert.Equal([ExceptionType.PageFromOtherBook], Types(foreign));
        Assert.Equal(PageBarcodeStatus.OtherBook, foreign.Pages.Single(p => p.ScanSequence == 3).BarcodeStatus);
        Assert.Equal([ExceptionType.PageOrder], Types(Book($"{Serial}-03", $"{Serial}-02")));
        Assert.Equal([ExceptionType.PageOrder], Types(Book($"{Serial}-02", $"{Serial}-02")));
    }

    [Fact]
    public void Page_barcodes_are_read_from_a_scan_and_do_not_turn_blank_pages_into_written_ones()
    {
        var reading = ScannedBooks.Read(new AnswerBookContent(SidewaysPages: [3], PageBarcode: n => $"{Serial}-{n + 1:00}"));
        Assert.Null(reading.Pages[0].Barcode);
        Assert.Equal(Enumerable.Range(2, 9).Select(n => $"{Serial}-{n:00}"), reading.Pages.Skip(1).Select(p => p.Barcode));
        Assert.Equal(5, reading.Pages.Count(p => p.Content == PageContent.Blank));
        Assert.Equal(Serial, reading.Barcode.Value);
    }

    [Fact]
    public void Barcode_and_its_number_are_covered_before_a_page_may_leave()
    {
        var renderer = new AnonymousPageRenderer();
        var pdf = AnswerBookScan.Pdf(new AnswerBookContent(SidewaysPages: [2], PageBarcode: n => n == 3 ? null : $"{Serial}-{n + 1:00}"));
        foreach (var (page, rotation) in new[] { (2, 0), (3, 90) })
        {
            var jpeg = renderer.Render(new ScanPageSource(pdf, "application/pdf", page), rotation, expectBarcode: true);
            Assert.True(jpeg is not null, $"Page {page} was withheld");
            using var image = SKBitmap.Decode(jpeg);
            Assert.True(image.Height > image.Width);
            Assert.Empty(BarcodeScanner.FindOnPage(image));
            // Where the bars and the number were printed there is only paper now.
            for (var x = 845 * image.Width / 1240; x < 1145 * image.Width / 1240; x += 3)
                for (var y = 24 * image.Height / 1754; y < 102 * image.Height / 1754; y += 3)
                    Assert.True(image.GetPixel(x, y).Green > 200, $"Ink left at {x},{y} on page {page}");
            if (Environment.GetEnvironmentVariable("GRADEX_SAVE_PAGES") is { Length: > 0 } folder) File.WriteAllBytes(Path.Combine(folder, $"masked-{page}.jpg"), jpeg);
        }
        Assert.Null(renderer.Render(new ScanPageSource(pdf, "application/pdf", 4), 0, expectBarcode: true));
        Assert.NotNull(renderer.Render(new ScanPageSource(pdf, "application/pdf", 4), 0, expectBarcode: false));
    }
}
