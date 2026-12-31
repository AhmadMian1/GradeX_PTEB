using GradeX.AI.Scanning;
using GradeX.Application.Common;
using GradeX.Application.Features.Scanning;
using GradeX.Domain.Scanning;
using GradeX.Tests.Shared;

namespace GradeX.UnitTests;

/// <summary>Reads each simulated answer book once; reading takes about a second.</summary>
public sealed class ScannedBooks
{
    private static readonly AnswerBookReader Reader = new();
    public AnswerBookReading Sample { get; } = Read(new AnswerBookContent());
    public AnswerBookReading WithAnomalies { get; } = Read(new AnswerBookContent(Barcode: "PB2026004417", RollNumber: "318204",
        RollNumberInWords: "Three One Eight Two Zero Four", PaperType: "B", CandidateSigned: false,
        DuplicatePages: [2], SidewaysPages: [3], DamagedPages: [4], FaintPages: [1], MarkedPages: [6]));

    public static AnswerBookReading Read(AnswerBookContent content)
    {
        var pdf = AnswerBookScan.Pdf(content);
        var info = Reader.Inspect(pdf);
        return Reader.ReadAsync([.. Enumerable.Range(1, info.PageCount).Select(p => new ScanPageSource(pdf, info.ContentType, p))], CancellationToken.None).GetAwaiter().GetResult();
    }
}

public class AnswerBookReaderTests(ScannedBooks books) : IClassFixture<ScannedBooks>
{
    private static CoverFieldReading Field(AnswerBookReading reading, CoverField field) => reading.Cover.Single(c => c.Field == field);

    [Fact]
    public void Ten_pages_are_received_five_written_and_five_blank()
    {
        var pages = books.Sample.Pages;
        Assert.Equal(10, pages.Count);
        Assert.Equal(5, pages.Count(p => p.Content == PageContent.Written));
        Assert.Equal(5, pages.Count(p => p.Content == PageContent.Blank));
        Assert.All(pages, p => Assert.True(p.Confidence >= 0.85));
        Assert.All(pages, p => Assert.NotEmpty(p.Thumbnail));
        Assert.Equal(1, books.Sample.CoverSequence);
        Assert.All(pages, p => Assert.Null(p.DuplicateOfSequence));
    }

    [Fact]
    public void Barcode_is_read_and_confirmed_by_the_printed_number()
    {
        var barcode = books.Sample.Barcode;
        Assert.Equal("123456789", barcode.Value);
        Assert.Equal("Code 128", barcode.Format);
        Assert.True(barcode.Confidence >= 0.95);
        Assert.Equal(1, barcode.PageSequence);
        Assert.NotNull(barcode.Image);
        Assert.Equal("PB2026004417", books.WithAnomalies.Barcode.Value);
    }

    [Fact]
    public void Roll_number_figures_and_words_agree()
    {
        var roll = Field(books.Sample, CoverField.RollNumber);
        Assert.Equal("241056", roll.Value);
        Assert.True(roll.Confidence >= 0.85, roll.Evidence);
        Assert.Contains("agree", roll.Evidence);
        Assert.Equal("318204", Field(books.WithAnomalies, CoverField.RollNumber).Value);
    }

    [Fact]
    public void Cover_fields_are_read_from_the_handwriting()
    {
        Assert.Equal("MATH-113", Field(books.Sample, CoverField.SubjectCode).Value);
        Assert.Equal("Applied Mathematics", Field(books.Sample, CoverField.SubjectName).Value);
        Assert.Equal("2026-06-15", Field(books.Sample, CoverField.ExamDate).Value);
        Assert.Equal("A", Field(books.Sample, CoverField.PaperType).Value);
        Assert.Equal("B", Field(books.WithAnomalies, CoverField.PaperType).Value);
        Assert.Equal("Present", Field(books.Sample, CoverField.CandidateSignature).Value);
        Assert.Equal("Not found", Field(books.WithAnomalies, CoverField.CandidateSignature).Value);
        Assert.Equal("Blank", Field(books.Sample, CoverField.MarksTable).Value);
        Assert.All(books.Sample.Cover, f => Assert.NotNull(f.Image));
    }

    [Fact]
    public void Unusual_pages_are_found()
    {
        var pages = books.WithAnomalies.Pages;
        // Cover, faint page 1, page 2 and its rescan, sideways page 3, torn page 4, then the blank pages with a stray mark on page 6.
        Assert.Equal(11, pages.Count);
        Assert.Equal(Readability.Unreadable, pages[1].Readability);
        Assert.Equal(PageContent.Written, pages[1].Content);
        Assert.Equal(3, pages[3].DuplicateOfSequence);
        Assert.Equal(90, pages[4].RotationDegrees);
        Assert.True(pages[5].IsDamaged);
        Assert.Equal(PageContent.Uncertain, pages[7].Content);
        Assert.Equal(PageContent.Blank, pages[8].Content);

        Assert.Equal(PageClassification.Unreadable, PageRules.Classify(pages[1]));
        Assert.Equal(PageClassification.SuspectedDuplicate, PageRules.Classify(pages[3]));
        Assert.Equal(PageClassification.Rotated, PageRules.Classify(pages[4]));
        Assert.Equal(PageClassification.Damaged, PageRules.Classify(pages[5]));
        Assert.Equal(PageClassification.Uncertain, PageRules.Classify(pages[7]));
        Assert.Equal(PageClassification.Blank, PageRules.Classify(pages[8]));
        Assert.Equal(PageClassification.Written, PageRules.Classify(pages[2]));
    }

    [Fact]
    public void A_book_with_the_cover_missing_is_read_without_one()
    {
        var reading = ScannedBooks.Read(new AnswerBookContent(PrintBarcode: false, WrittenInsidePages: 1, BlankInsidePages: 1));
        Assert.Null(reading.Barcode.Value);
        Assert.Equal(0, reading.Barcode.Confidence);
    }

    [Fact]
    public void Answer_books_may_have_more_pages_than_question_papers()
    {
        var reader = new AnswerBookReader();
        var pdf = AnswerBookScan.Pdf(new AnswerBookContent(WrittenInsidePages: 10, BlankInsidePages: 30));
        Assert.Equal(41, reader.Inspect(pdf).PageCount);
        Assert.Throws<BusinessRuleException>(() => reader.Inspect([1, 2, 3, 4]));
    }
}

public class ScanningRuleTests
{
    [Theory]
    [InlineData("Two Four One Zero Five Six", "241056")]
    [InlineData("two four one tero five six", "241056")]
    [InlineData("Two Lakh Forty One Thousand Fifty Six", "241056")]
    [InlineData("three hundred and twelve", "312")]
    [InlineData("Taree One Eight Two zero Four", "318204")]
    [InlineData("not a number", null)]
    [InlineData("", null)]
    public void Roll_numbers_in_words_become_digits(string words, string? digits) => Assert.Equal(digits, NumberWords.ToDigits(words));

    [Theory]
    [InlineData("Applied Mathematics-I", "Applied Mathematics", true)]
    [InlineData("Applied Mathematics-I", "Aplied Mathematics I", true)]
    [InlineData("DAE First Annual Examination, 2026", "DAE First Annual Examination 2026", true)]
    [InlineData("Applied Mathematics-I", "Engineering Drawing", false)]
    public void Handwritten_names_match_official_ones(string official, string written, bool matches) =>
        Assert.Equal(matches, TextMatch.Similarity(official, written) >= 0.75);

    [Fact]
    public void Codes_match_ignoring_spaces_and_punctuation()
    {
        Assert.True(TextMatch.Same("MATH-113", "math 113"));
        Assert.False(TextMatch.Same("MATH-113", "MATH-114"));
    }

    [Theory]
    [InlineData("CIT", "Civil Technology", "Civil", true)]
    [InlineData("CIT", "Civil Technology", "civil tech", true)]
    [InlineData("CIT", "Civil Technology", "CIT", true)]
    [InlineData("ELT", "Electrical Technology", "Electrical", true)]
    [InlineData("CIT", "Civil Technology", "Electrical", false)]
    [InlineData("MET", "Mechanical Technology", "Chemical", false)]
    public void Technology_on_the_cover_matches_by_code_or_name_without_the_word_technology(string code, string name, string written, bool matches) =>
        Assert.Equal(matches, TextMatch.SameTechnology(code, name, written));

    [Theory]
    [InlineData(CoverField.ExamDate, "15-06-2026", "2026-06-15")]
    [InlineData(CoverField.ExamDate, "2026-06-15", "2026-06-15")]
    [InlineData(CoverField.PaperType, "a", "A")]
    [InlineData(CoverField.RollNumber, " 241 056 ", "241056")]
    [InlineData(CoverField.SubjectCode, "math-113", "MATH-113")]
    [InlineData(CoverField.Technology, "  ", null)]
    public void Typed_cover_values_are_normalized(CoverField field, string value, string? expected) => Assert.Equal(expected, CoverFields.Normalize(field, value));

    [Fact]
    public void Impossible_cover_values_are_refused()
    {
        Assert.Throws<BusinessRuleException>(() => CoverFields.Normalize(CoverField.ExamDate, "31-02-2026"));
        Assert.Throws<BusinessRuleException>(() => CoverFields.Normalize(CoverField.CandidateSignature, "Maybe"));
    }

    [Fact]
    public void Serial_numbers_are_compared_without_spaces_or_case()
    {
        Assert.Equal("PB000123", BookletVerifier.NormalizeSerial(" pb 000123 "));
        Assert.Null(BookletVerifier.NormalizeSerial("   "));
    }

    [Fact]
    public void Pages_are_accounted_for_only_when_written_blank_or_settled_by_a_person()
    {
        var book = new AnswerBook { Code = "AB", Pages = [Page(1, PageClassification.Written, cover: true), Page(2, PageClassification.Written), Page(3, PageClassification.Blank),
            Page(4, PageClassification.Uncertain), Page(5, PageClassification.Damaged, reviewed: true)] };
        BookletVerifier.Recount(book);
        Assert.Equal((5, 3, 1, 1), (book.PageCount, book.WrittenPages, book.BlankPages, book.UnaccountedPages));
        Assert.Equal(InventoryStatus.Uncertain, book.InventoryStatus);

        book.Pages.First(p => p.ScanSequence == 4).Classification = PageClassification.Blank;
        BookletVerifier.Recount(book);
        Assert.Equal((5, 3, 2, 0), (book.PageCount, book.WrittenPages, book.BlankPages, book.UnaccountedPages));
        Assert.Equal(InventoryStatus.Complete, book.InventoryStatus);
        Assert.Contains("cannot be named", book.InventoryNote);
    }

    [Fact]
    public void Inventory_is_uncertain_when_the_cover_is_not_first()
    {
        var book = new AnswerBook { Code = "AB", Pages = [Page(1, PageClassification.Written), Page(2, PageClassification.Written, cover: true)] };
        BookletVerifier.Recount(book);
        Assert.Equal(InventoryStatus.Uncertain, book.InventoryStatus);
    }

    [Fact]
    public void Missing_pages_stay_confirmed_only_when_a_person_said_so()
    {
        var book = new AnswerBook { Code = "AB", InventoryStatus = InventoryStatus.ConfirmedMissing, InventoryNote = "Stub of a torn sheet", Pages = [Page(1, PageClassification.Written, cover: true)] };
        BookletVerifier.Recount(book);
        Assert.Equal(InventoryStatus.ConfirmedMissing, book.InventoryStatus);
    }

    private static AnswerBookPage Page(int sequence, PageClassification classification, bool cover = false, bool reviewed = false) =>
        new() { ScanSequence = sequence, Classification = classification, IsCover = cover, IsReviewed = reviewed, Fingerprint = "" };
}

/// <summary>An answer-book page with a header of labelled lines, used as the front page in answer checking.</summary>
public class HeaderPageReaderTests
{
    private static readonly AnswerBookReading Reading = new AnswerBookReader()
        .ReadAsync([new ScanPageSource(AnswerBookScan.HeaderPageJpeg(), "image/jpeg", 1)], CancellationToken.None, cover: 1).GetAwaiter().GetResult();
    private static CoverFieldReading Field(CoverField field) => Reading.Cover.Single(c => c.Field == field);

    [Fact]
    public void Each_value_is_read_after_its_printed_label()
    {
        Assert.Equal("123456789", Reading.Barcode.Value);
        Assert.Equal("482915", Field(CoverField.RollNumber).Value);
        Assert.Equal("CIT-214", Field(CoverField.SubjectCode).Value);
        Assert.Equal("Computer Applications", Field(CoverField.SubjectName).Value);
        Assert.Equal("Information Technology", Field(CoverField.Technology).Value);
        Assert.Equal("2027-05-15", Field(CoverField.ExamDate).Value);
        Assert.Equal("A", Field(CoverField.PaperType).Value);
        Assert.Equal("Muhammad Ali", Reading.CandidateName?.Value);
    }

    [Fact]
    public void Details_this_page_does_not_have_are_left_empty_for_a_person()
    {
        foreach (var field in new[] { CoverField.RollNumberInWords, CoverField.ExaminationName, CoverField.CandidateSignature, CoverField.SuperintendentSignature, CoverField.MarksTable })
        {
            Assert.Null(Field(field).Value);
            Assert.StartsWith("This page has no", Field(field).Evidence);
        }
    }
}

/// <summary>Inside pages that print a header naming the candidate: accepted, and the header never leaves the server.</summary>
public class PageHeaderTests
{
    private static readonly byte[] Page = AnswerBookScan.HeaderPageJpeg();

    [Fact]
    public void A_page_with_a_header_is_an_inside_page_and_its_thumbnail_hides_the_header()
    {
        var prepared = new AnswerPageImages().Prepare(new ScanPageSource(Page, "image/jpeg", 1));
        Assert.True(prepared.LooksLikeInsidePage);
        using var thumbnail = SkiaSharp.SKBitmap.Decode(prepared.Thumbnail);
        Assert.True(White(thumbnail, 70, 230, 1170, 410, 1240), "The roll number, name and subject rows must be painted over in the thumbnail.");
    }

    [Fact]
    public void The_header_is_painted_over_before_the_page_is_sent()
    {
        var sent = new AnonymousPageRenderer().Render(new ScanPageSource(Page, "image/jpeg", 1), 0, expectBarcode: false);
        Assert.NotNull(sent);
        using var image = SkiaSharp.SKBitmap.Decode(sent);
        Assert.True(White(image, 70, 230, 1170, 410, 1240), "The roll number, name and subject rows must be painted over.");
        Assert.True(White(image, 880, 30, 1180, 116, 1240), "The barcode must be painted over.");
    }

    [Fact]
    public void A_real_front_page_is_still_refused()
    {
        var front = AnswerBookScan.CoverJpeg(new AnswerBookContent());
        Assert.False(new AnswerPageImages().Prepare(new ScanPageSource(front, "image/jpeg", 1)).LooksLikeInsidePage);
        Assert.Null(new AnonymousPageRenderer().Render(new ScanPageSource(front, "image/jpeg", 1), 0, expectBarcode: false));
    }

    /// <summary>Whether an area, given in the coordinates of a page <paramref name="width"/> wide, is (almost) all white.</summary>
    private static bool White(SkiaSharp.SKBitmap image, int left, int top, int right, int bottom, int width)
    {
        var scale = image.Width / (double)width;
        long dark = 0, all = 0;
        for (var y = (int)(top * scale); y < (int)(bottom * scale); y++)
            for (var x = (int)(left * scale); x < (int)(right * scale); x++, all++)
                if (image.GetPixel(x, y).Red < 200) dark++;
        return dark <= all / 500;
    }
}
