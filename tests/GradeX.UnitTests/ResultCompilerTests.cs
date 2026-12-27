using GradeX.Application.Features.Results;
using GradeX.Domain.Results;

namespace GradeX.UnitTests;

public class ResultCompilerTests
{
    private static CandidateSubjectResult Subject(SubjectResultStatus status, decimal? obtained, decimal maximum = 100) =>
        new() { Status = status, ObtainedMarks = obtained, PaperMaximumMarks = maximum, MaximumMarks = maximum };

    [Fact]
    public void Five_approved_subjects_add_up_to_392_of_500()
    {
        // Illustrative marks only, not an official PBTE result.
        var result = new CandidateResult
        {
            MaximumMarks = 500,
            Subjects = [.. new[] { 75m, 82m, 68m, 79m, 88m }.Select(m => Subject(SubjectResultStatus.Approved, m))]
        };
        ResultCompiler.Totals(result);
        Assert.Equal((CandidateResultStatus.Complete, 392m, 78.4m), (result.Status, result.ObtainedMarks, result.Percentage));
    }

    [Theory]
    [InlineData(SubjectResultStatus.Pending, CandidateResultStatus.Pending)]
    [InlineData(SubjectResultStatus.Missing, CandidateResultStatus.Pending)]
    [InlineData(SubjectResultStatus.Incomplete, CandidateResultStatus.Exception)]
    [InlineData(SubjectResultStatus.Duplicate, CandidateResultStatus.Exception)]
    [InlineData(SubjectResultStatus.Invalid, CandidateResultStatus.Exception)]
    public void A_subject_without_approved_full_marks_leaves_no_total(SubjectResultStatus subject, CandidateResultStatus expected)
    {
        var result = new CandidateResult { MaximumMarks = 200, Subjects = [Subject(SubjectResultStatus.Approved, 70), Subject(subject, 60)] };
        ResultCompiler.Totals(result);
        Assert.Equal((expected, (decimal?)null, (decimal?)null), (result.Status, result.ObtainedMarks, result.Percentage));
    }

    [Fact]
    public void No_registered_subjects_is_an_exception_and_percentages_keep_four_places()
    {
        var result = new CandidateResult { MaximumMarks = 0 };
        ResultCompiler.Totals(result);
        Assert.Equal(CandidateResultStatus.Exception, result.Status);
        Assert.Equal(66.6667m, ResultCompiler.Percentage(200, 300));
        Assert.Null(ResultCompiler.Percentage(1, 0));
    }
}
