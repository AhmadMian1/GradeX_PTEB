using GradeX.AI.Papers;
using GradeX.Application.Common;
using GradeX.Domain.Academics;

namespace GradeX.UnitTests;

public class AnswerKeyInterpreterTests
{
    private static DocumentText Text(double confidence, params string[] lines) =>
        new("test", [new TextPage(1, false, [.. lines.Select(l => new TextLine(l, confidence))])]);
    private static DocumentText Text(params string[] lines) => Text(0.95, lines);

    // Q1 has four short parts, Q2 two long parts, Q3 is a numerical question.
    private static readonly KeyQuestion[] Paper =
    [
        new(1, "1(i)", AnswerType.Short), new(2, "1(ii)", AnswerType.Short), new(3, "1(iii)", AnswerType.Short), new(4, "1(iv)", AnswerType.Short),
        new(5, "2(a)", AnswerType.Long), new(6, "2(b)", AnswerType.Long), new(7, "3", AnswerType.Numerical)
    ];

    private static Dictionary<int, KeyAnswerReading> Read(DocumentText text) => new AnswerKeyInterpreter().ReadAnswers(text, Paper).ToDictionary(a => a.QuestionId);

    [Fact]
    public void Follows_question_numbers_and_keeps_lines_together()
    {
        var answers = Read(Text(
            "OFFICIAL ANSWER KEY - SAMPLE FOR TESTING",
            "Q.2 (a) A transformer changes the voltage of alternating current.",
            "It works by mutual induction between two coils.",
            "(b) Ohm's law: current is proportional to voltage.",
            "Q3. Power P = V x I = 230 x 2",
            "P = 460 W"));
        Assert.Equal("A transformer changes the voltage of alternating current.\nIt works by mutual induction between two coils.", answers[5].Text);
        Assert.Equal("Ohm's law: current is proportional to voltage.", answers[6].Text);
        Assert.Equal(460m, answers[7].NumericalAnswer);
        Assert.Equal("W", answers[7].Unit);
        Assert.DoesNotContain(1, answers.Keys);
    }

    [Fact]
    public void Reads_a_line_of_several_short_answers()
    {
        var answers = Read(Text("Q1. (i) b (ii) c (iii) a (iv) d"));
        Assert.Equal("(b)", answers[1].Text);
        Assert.Equal("(d)", answers[4].Text);
        Assert.Contains("several", answers[3].Note);
    }

    [Fact]
    public void Ordinary_text_that_starts_with_a_number_stays_text()
    {
        var answers = Read(Text("2(a) Three reasons:", "12. this is not a question of the paper", "1.5 kg is also text"));
        Assert.Equal("Three reasons:\n12. this is not a question of the paper\n1.5 kg is also text", answers[5].Text);
    }

    [Fact]
    public void Doubtful_readings_get_lower_confidence_and_a_note()
    {
        var answers = Read(Text(0.9, "Q3 Use the formula for power.", "Q2(a) yes", "Q2 (a) more text later"));
        Assert.True(answers[7].Confidence < 0.85, "A numerical answer without a final value needs checking.");
        Assert.Contains("final value", answers[7].Note);
        Assert.True(answers[5].Confidence < 0.85, "A number that appears twice needs checking.");
        Assert.Contains("more than once", answers[5].Note);
    }

    [Fact]
    public void Clear_answers_keep_the_confidence_of_the_text()
    {
        var answers = Read(Text(0.96, "Ans 2(b) Resistance opposes the flow of current."));
        Assert.Equal(0.96, answers[6].Confidence, 3);
        Assert.Null(answers[6].Note);
    }
}
