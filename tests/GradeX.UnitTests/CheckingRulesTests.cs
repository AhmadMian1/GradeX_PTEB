using GradeX.Application.Common;
using GradeX.Application.Features.Checking;
using GradeX.Domain.Academics;
using GradeX.Domain.Checking;

namespace GradeX.UnitTests;

/// <summary>The rules of the three-step checking flow (user decision, 2026-12-30).</summary>
public class CheckingRulesTests
{
    private static readonly DateTime Now = new(2026, 12, 30, 12, 0, 0, DateTimeKind.Utc);

    private static ReadQuestion Q(string number, decimal marks, double confidence = 0.95, params ReadQuestion[] children) =>
        new(number, $"Question {number}", AnswerType.Long, marks, null, true, null, 1, confidence, null, children);

    [Fact]
    public void Only_the_highest_marks_count_where_a_part_says_attempt_any()
    {
        var lines = new[]
        {
            new MarkLine("Section A", null, 4, 5), new MarkLine("Section A", null, 5, 5),
            new MarkLine("Section B", 2, 10, 10), new MarkLine("Section B", 2, 3, 10), new MarkLine("Section B", 2, 7, 10)
        };
        Assert.Equal((26m, 30m), CheckingRules.Total(lines));
        // Fewer answered than asked: everything counts.
        Assert.Equal((13m, 20m), CheckingRules.Total([new MarkLine("B", 3, 10, 10), new MarkLine("B", 3, 3, 10)]));
    }

    [Fact]
    public void Each_top_level_question_is_one_to_mark_with_its_sub_parts_in_its_text()
    {
        var parts = new[]
        {
            new ReadPart("Section A", null, 10, null, [Q("1", 5), Q("2", 0, 0.9, Q("(a)", 2), Q("(b)", 3, 0.6))]),
            new ReadPart("Section B", "Attempt any one.", 10, 1, [Q("3", 0, 0.95)])
        };
        var questions = CheckingRules.Questions(parts);
        Assert.Equal([1, 2, 3], questions.Select(q => q.Sequence));
        Assert.Equal(5m, questions[1].Marks);
        Assert.Contains("(b) Question (b) (3 marks)", questions[1].Text);
        Assert.Equal(0.6, questions[1].Confidence);
        Assert.Equal(1, questions[2].PartAttemptCount);
        // Marks that could not be read are left for a person, never guessed.
        Assert.Equal(0m, questions[2].Marks);
        Assert.True(questions[2].Confidence < CheckingRules.Reliable);
        Assert.Contains("marks could not be read", questions[2].ReviewReason);
    }

    [Fact]
    public void An_ai_mark_stays_within_the_marks_of_the_question_and_says_it_was_made_without_a_key()
    {
        var question = CheckingRules.ToEvaluation(new CheckingQuestion { Sequence = 1, Part = "A", Number = "1", Text = "Define a vector.", Marks = 5 });
        Assert.Null(question.ModelAnswer);
        Assert.Equal(CheckingRules.WholeAnswer, Assert.Single(question.Criteria).Description);

        var answer = new AnswerToMark("Q1", [2, 3], "A vector has size and direction.", null);
        var pieces = new[] { new ReadResult("Q1", [2, 3], "A vector has size and direction.", 0.95, 0.95, null) };
        var over = CheckingRules.AiMark(1, 1, 10, question, answer, pieces, new MarkResult("Q1", [new CriterionMark(1, 7, "Good.")], 0.9, "Right.", "Well done.", null), [], [], Now);
        Assert.Equal((true, 5m, "2,3"), (over.Answered, over.Marks, over.Pages));
        Assert.Contains("without an approved answer key", over.ReviewReason);
        Assert.Contains("outside 0 to 5", over.ReviewReason);

        var unsure = CheckingRules.AiMark(1, 1, 10, question, answer, [pieces[0] with { ReadingConfidence = 0.5 }],
            new MarkResult("Q1", [new CriterionMark(1, 3, "Part.")], 0.6, "Partly.", "Add more.", null), [], [], Now);
        Assert.Contains("handwriting", unsure.ReviewReason);
        Assert.Contains("not certain of the marks", unsure.ReviewReason);

        var missing = CheckingRules.AiMark(1, 1, 10, question, null, [], null, [4], [5], Now);
        Assert.Equal((false, 0m), (missing.Answered, missing.Marks));
        Assert.Contains("page 4 was not sent", missing.ReviewReason);
        Assert.Contains("writing on page 5", missing.ReviewReason);
    }

    [Theory]
    [InlineData(" cit-214 ", "CIT-214")]
    [InlineData("math  113", "MATH 113")]
    public void Subject_codes_are_compared_in_one_form(string typed, string stored) => Assert.Equal(stored, CheckingRules.SubjectCode(typed));
}
