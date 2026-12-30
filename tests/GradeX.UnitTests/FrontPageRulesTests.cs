using GradeX.Application.Common;
using GradeX.Application.Features.FrontPages;
using GradeX.Domain.FrontPages;
using GradeX.Domain.Scanning;

namespace GradeX.UnitTests;

public class FrontPageRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 30);

    private static Dictionary<FrontPageField, string?> Valid() => new()
    {
        [FrontPageField.Barcode] = "123456789", [FrontPageField.SerialNumber] = "123456789", [FrontPageField.RollNumber] = "241056",
        [FrontPageField.RollNumberInWords] = "Two Four One Zero Five Six", [FrontPageField.ExamDate] = "2026-06-15", [FrontPageField.PaperType] = "A",
        [FrontPageField.CandidateSignature] = "Present"
    };

    private static IEnumerable<FrontPageField> Problems(Dictionary<FrontPageField, string?> v) => FrontPageRules.Check(v, Today).Select(p => p.Field);

    [Fact]
    public void Accepts_a_complete_front_page() => Assert.Empty(FrontPageRules.Check(Valid(), Today));

    [Fact]
    public void Needs_the_barcode_or_the_serial_and_a_roll_number()
    {
        var v = Valid();
        (v[FrontPageField.Barcode], v[FrontPageField.SerialNumber], v[FrontPageField.RollNumber], v[FrontPageField.RollNumberInWords]) = (null, null, null, null);
        Assert.Equal([FrontPageField.Barcode, FrontPageField.RollNumber], Problems(v));
        v[FrontPageField.SerialNumber] = "123456789";
        Assert.Equal([FrontPageField.RollNumber], Problems(v));
    }

    [Theory]
    [InlineData(FrontPageField.SerialNumber, "123456780")]
    [InlineData(FrontPageField.RollNumber, "24105X")]
    [InlineData(FrontPageField.RollNumber, "241")]
    [InlineData(FrontPageField.RollNumberInWords, "Two Four One Zero Five Seven")]
    [InlineData(FrontPageField.ExamDate, "2027-01-01")]
    [InlineData(FrontPageField.ExamDate, "next Monday")]
    [InlineData(FrontPageField.PaperType, "C")]
    [InlineData(FrontPageField.CandidateSignature, "Maybe")]
    public void Refuses_values_that_do_not_fit(FrontPageField field, string value)
    {
        var v = Valid();
        v[field] = value;
        Assert.Contains(field, Problems(v));
    }

    [Theory]
    [InlineData(FrontPageField.ExamDate, "15/06/2026", "2026-06-15")]
    [InlineData(FrontPageField.ExamDate, "15-06-2026", "2026-06-15")]
    [InlineData(FrontPageField.RollNumber, " 241 056 ", "241056")]
    [InlineData(FrontPageField.PaperType, "b", "B")]
    [InlineData(FrontPageField.Technology, "  Civil   Technology ", "Civil Technology")]
    [InlineData(FrontPageField.Technology, "   ", null)]
    public void Normalizes_what_was_typed_or_read(FrontPageField field, string value, string? expected) =>
        Assert.Equal(expected, FrontPageRules.Normalize(field, value));

    [Theory]
    [InlineData("241056", 0.9, FrontPageFieldState.Read)]
    [InlineData("241056", 0.84, FrontPageFieldState.Unclear)]
    [InlineData(null, 0.99, FrontPageFieldState.Missing)]
    public void Below_85_percent_a_person_must_check(string? value, double confidence, FrontPageFieldState state) =>
        Assert.Equal(state, FrontPageRules.StateOf(value, confidence));

    [Fact]
    public void Fills_in_only_what_the_reader_found()
    {
        var reading = new AnswerBookReading("test", [], new BarcodeReading("123456789", 0.99, "CODE_128", 1, null, "Read.", "123456789", 0.7),
            1, [new CoverFieldReading(CoverField.RollNumber, "241056", 0.95, "Read.", null), new CoverFieldReading(CoverField.PaperType, "a", 0.5, "Faint.", null)]);
        var fields = FrontPageRules.FromReading(reading).ToDictionary(f => f.Field);
        Assert.Equal(Enum.GetValues<FrontPageField>().Length, fields.Count);
        Assert.Equal(("123456789", FrontPageFieldState.Read), (fields[FrontPageField.Barcode].Value, fields[FrontPageField.Barcode].State));
        // The printed number agrees with the decoded barcode, which confirms it.
        Assert.Equal(("123456789", FrontPageFieldState.Read), (fields[FrontPageField.SerialNumber].Value, fields[FrontPageField.SerialNumber].State));
        Assert.Equal(("A", FrontPageFieldState.Unclear), (fields[FrontPageField.PaperType].Value, fields[FrontPageField.PaperType].State));
        Assert.Equal((null, FrontPageFieldState.Missing), (fields[FrontPageField.Technology].Value, fields[FrontPageField.Technology].State));
        Assert.Null(fields[FrontPageField.CandidateName].Value);
        Assert.Contains("official record", fields[FrontPageField.CandidateName].Evidence);
    }

    [Fact]
    public void A_misread_serial_is_taken_from_the_barcode_and_left_for_a_person_to_check()
    {
        var reading = new AnswerBookReading("test", [], new BarcodeReading("123456789", 0.6, "Code 128", 1, null, "Disagree.", "-23456768S", 0.4), 1, []);
        var fields = FrontPageRules.FromReading(reading).ToDictionary(f => f.Field);
        Assert.Equal(("123456789", FrontPageFieldState.Read), (fields[FrontPageField.Barcode].Value, fields[FrontPageField.Barcode].State));
        var serial = fields[FrontPageField.SerialNumber];
        Assert.Equal(("123456789", FrontPageFieldState.Unclear), (serial.Value, serial.State));
        Assert.Contains("-23456768S", serial.Evidence);
        // Once a person ticks it as checked, the two agree and the page can be saved.
        Assert.Empty(FrontPageRules.Check(new Dictionary<FrontPageField, string?> { [FrontPageField.Barcode] = "123456789", [FrontPageField.SerialNumber] = serial.Value, [FrontPageField.RollNumber] = "482915" }, new DateOnly(2027, 6, 1)));
    }

    [Fact]
    public void A_date_after_today_is_saved_only_once_a_person_confirms_it()
    {
        var values = new Dictionary<FrontPageField, string?> { [FrontPageField.Barcode] = "123456789", [FrontPageField.RollNumber] = "482915", [FrontPageField.ExamDate] = "2027-05-15" };
        var today = new DateOnly(2026, 12, 30);
        Assert.Contains(FrontPageRules.Check(values, today), p => p.Field == FrontPageField.ExamDate && p.Message.Contains("tick Checked"));
        Assert.Empty(FrontPageRules.Check(values, today, new HashSet<FrontPageField> { FrontPageField.ExamDate }));
    }

    [Fact]
    public void The_name_is_read_only_on_front_pages_with_a_name_row()
    {
        var barcode = new BarcodeReading(null, 0, null, 1, null, "None.");
        var withRow = FrontPageRules.FromReading(new AnswerBookReading("test", [], barcode, 1, [], new NameReading("Test Candidate", 0.95, "Read.", true)))
            .Single(f => f.Field == FrontPageField.CandidateName);
        Assert.Equal(("Test Candidate", FrontPageFieldState.Read), (withRow.Value, withRow.State));
        var withoutRow = FrontPageRules.FromReading(new AnswerBookReading("test", [], barcode, 1, [], new NameReading(null, 0, "This front page has no row for the candidate's name.", false)))
            .Single(f => f.Field == FrontPageField.CandidateName);
        Assert.Equal((null, FrontPageFieldState.Missing), (withoutRow.Value, withoutRow.State));
        Assert.Contains("no row for the candidate's name", withoutRow.Evidence);
    }

    [Fact]
    public void A_barcode_that_was_not_decoded_is_left_empty()
    {
        var reading = new AnswerBookReading("test", [], new BarcodeReading("123456789", 0.7, null, 1, null, "Printed only.", "123456789", 0.9), 1, []);
        var fields = FrontPageRules.FromReading(reading).ToDictionary(f => f.Field);
        Assert.Null(fields[FrontPageField.Barcode].Value);
        Assert.Equal("123456789", fields[FrontPageField.SerialNumber].Value);
    }
}
