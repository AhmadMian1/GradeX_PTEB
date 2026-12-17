using GradeX.Application.Common;
using GradeX.Domain.Academics;

namespace GradeX.UnitTests;

public class PaperRulesTests
{
    private static Question Q(string number, decimal marks, bool compulsory = false, string? choice = null, int? attempt = null, params Question[] children)
    {
        var q = new Question { Number = number, Text = "t", MaximumMarks = marks, IsCompulsory = compulsory, ChoiceGroup = choice, AttemptCount = attempt };
        foreach (var child in children) { child.Parent = q; q.Children.Add(child); }
        return q;
    }

    private static PaperVersion Version(decimal total, params PaperPart[] parts) => new() { TotalMarks = total, Parts = parts };
    private static PaperPart Part(decimal marks, int? attempt, params Question[] questions) =>
        new() { Title = "Part I", MaximumMarks = marks, AttemptCount = attempt, Questions = questions };
    private static Question[] Equal(int count, decimal marks) => [.. Enumerable.Range(1, count).Select(i => Q(i.ToString(), marks))];

    [Fact]
    public void Attempt_any_five_out_of_seven_adds_up()
    {
        var part = Part(10, 5, Equal(7, 2));
        Assert.Empty(PaperRules.FindIssues(Version(10, part)));
        Assert.Equal("Attempt any 5 out of 7", PaperRules.DescribeRule(5, [.. part.Questions]));
    }

    [Fact]
    public void Attempting_everything_sums_all_questions() =>
        Assert.Empty(PaperRules.FindIssues(Version(7, Part(7, null, Q("1", 3), Q("2", 4)))));

    [Fact]
    public void A_compulsory_question_may_differ_from_the_optional_ones()
    {
        Assert.Empty(PaperRules.FindIssues(Version(20, Part(20, 2, Q("1", 12, compulsory: true), Q("2", 8), Q("3", 8)))));
        Assert.Contains("equal marks", Assert.Single(PaperRules.FindIssues(Version(20, Part(20, 2, Q("1", 12), Q("2", 8), Q("3", 8))))));
    }

    [Fact]
    public void Alternatives_count_once()
    {
        var part = Part(15, null, Q("1", 5), Q("2", 10, choice: "A"), Q("3", 10, choice: "A"));
        Assert.Empty(PaperRules.FindIssues(Version(15, part)));
        Assert.Equal("Attempt all", PaperRules.DescribeRule(null, [.. part.Questions]));
    }

    [Fact]
    public void Broken_rules_are_reported()
    {
        string Issues(PaperVersion v) => string.Join(" ", PaperRules.FindIssues(v));
        Assert.Contains("at least one part", Issues(Version(10)));
        Assert.Contains("at least one question", Issues(Version(10, Part(10, null))));
        Assert.Contains("only 2 questions", Issues(Version(10, Part(10, 3, Equal(2, 5)))));
        Assert.Contains("compulsory", Issues(Version(5, Part(5, 1, Q("1", 5, true), Q("2", 5, true), Q("3", 5)))));
        Assert.Contains("two alternative", Issues(Version(5, Part(5, null, Q("1", 5, choice: "A")))));
        Assert.Contains("equal marks", Issues(Version(5, Part(5, null, Q("1", 5, choice: "A"), Q("2", 4, choice: "A")))));
        Assert.Contains("more than once", Issues(Version(10, Part(10, null, Q("1", 5), Q("1", 5)))));
        Assert.Contains("paper total is 50", Issues(Version(50, Part(10, null, Equal(2, 5)))));
    }

    [Fact]
    public void Subquestions_must_add_up_to_their_question()
    {
        var good = Q("1", 10, attempt: 2, children: [Q("a", 5), Q("b", 5), Q("c", 5)]);
        Assert.Empty(PaperRules.FindIssues(Version(10, Part(10, null, good))));
        var bad = Q("1", 10, children: [Q("a", 5), Q("b", 4)]);
        Assert.Contains("question 1: the questions to attempt add up to 9", Assert.Single(PaperRules.FindIssues(Version(10, Part(10, null, bad)))));
    }

    [Fact]
    public void Only_the_lowest_level_receives_answers()
    {
        var version = Version(10, Part(10, null, Q("1", 4), Q("2", 6, children: [Q("a", 2), Q("b", 4, children: [Q("i", 2), Q("ii", 2)])])));
        Assert.Equal(["1", "2(a)", "2(b)(i)", "2(b)(ii)"], PaperRules.Leaves(version).Select(PaperRules.FullNumber));
    }
}

public class AcademicEntityTests
{
    [Theory]
    [InlineData("09:00", "11:59", 180, true)]
    [InlineData("09:00", "12:00", 180, false)]
    [InlineData("09:00", "11:00", 180, true)]
    public void Papers_overlap_only_when_their_times_do(string first, string second, int minutes, bool overlaps)
    {
        Paper At(string time, int duration) => new() { Title = "t", PaperType = "A", ExamDate = new(2027, 5, 3), StartTime = TimeOnly.Parse(time), DurationMinutes = duration };
        Assert.Equal(overlaps, At(first, minutes).OverlapsWith(At(second, 60)));
        Assert.Equal(overlaps, At(second, 60).OverlapsWith(At(first, minutes)));
        var otherDay = At(second, 60);
        otherDay.ExamDate = new(2027, 5, 4);
        Assert.False(At(first, minutes).OverlapsWith(otherDay));
    }

    [Fact]
    public void Examination_moves_only_along_its_life_cycle()
    {
        var exam = new Examination { Code = "X", Name = "X", Status = ExaminationStatus.Draft };
        Assert.True(exam.CanMoveTo(ExaminationStatus.Scheduled));
        Assert.False(exam.CanMoveTo(ExaminationStatus.InProgress));
        exam.Status = ExaminationStatus.Completed;
        Assert.DoesNotContain(Enum.GetValues<ExaminationStatus>(), exam.CanMoveTo);
    }

    [Fact]
    public void Official_list_must_describe_the_same_candidate()
    {
        var official = new OfficialRollNumber { RollNumber = "241056", RegistrationNumber = "R-1", CandidateName = "Ali  Raza", TechnologyId = 1 };
        Candidate Person(string number = "r-1", string name = "ali raza", int technology = 1) => new() { RegistrationNumber = number, FullName = name, TechnologyId = technology };
        Assert.Null(official.FindMismatch(Person()));
        Assert.Contains("officially belongs", official.FindMismatch(Person(number: "R-2")));
        Assert.Contains("names", official.FindMismatch(Person(name: "Ali Ahmed")));
        Assert.Contains("technology", official.FindMismatch(Person(technology: 2)));
    }

    [Fact]
    public void Rubric_points_must_equal_the_question_marks()
    {
        var question = new Question { Number = "1", Text = "t", MaximumMarks = 5, AnswerType = AnswerType.Numerical };
        var item = new RubricItem { Points = [new RubricPoint { Description = "Formula", Marks = 2 }] };
        Assert.Contains("points worth 2", RubricItem.FindIssue(question, item));
        item.Points.Add(new RubricPoint { Description = "Result", Marks = 3 });
        Assert.Contains("tolerance", RubricItem.FindIssue(question, item));
        item.NumericalTolerance = 0;
        Assert.Null(RubricItem.FindIssue(question, item));
    }

    [Fact]
    public void Csv_handles_quotes_blank_lines_and_byte_order_mark()
    {
        var rows = CsvReader.Parse("﻿A,B\r\n\r\n\"Khan, Ali\",\"say \"\"hi\"\"\"\r\n");
        Assert.Equal(2, rows.Count);
        Assert.Equal((3, "Khan, Ali", "say \"hi\""), (rows[1].Line, rows[1].Fields[0], rows[1].Fields[1]));
    }
}
