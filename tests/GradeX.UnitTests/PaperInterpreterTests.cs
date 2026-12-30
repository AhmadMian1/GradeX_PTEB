using GradeX.AI.Papers;
using GradeX.Application.Common;
using GradeX.Domain.Academics;

namespace GradeX.UnitTests;

public class PaperInterpreterTests
{
    private static DocumentText Text(double confidence, params string[] lines) =>
        new("test", [new TextPage(1, false, [.. lines.Select(l => new TextLine(l, confidence))])]);
    private static DocumentText Text(params string[] lines) => Text(0.99, lines);

    private static readonly string[] Heading =
    [
        "PUNJAB BOARD OF TECHNICAL EDUCATION, LAHORE",
        "DAE SECOND ANNUAL EXAMINATION, 2026",
        "Subject: Computer Applications Subject Code: COMP-305",
        "Technology: Electrical Technology Paper: B",
        "Time Allowed: 2 Hours 30 Minutes Maximum Marks: 75",
        "Date: 3rd July 2026 Session: 2025/26",
        "Note: Attempt all parts.",
    ];

    [Fact]
    public void Reads_the_labelled_details_of_the_heading()
    {
        var fields = new PaperInterpreter().ReadFields(Text([.. Heading, "PART - I", "1. Define a computer."])).ToDictionary(f => f.Field, f => f.Value);
        Assert.Equal("COMP-305", fields[PaperField.SubjectCode]);
        Assert.Equal("Computer Applications", fields[PaperField.SubjectName]);
        Assert.Equal("Electrical", fields[PaperField.Technology]);
        Assert.Equal("B", fields[PaperField.PaperType]);
        Assert.Equal("150", fields[PaperField.Duration]);
        Assert.Equal("75", fields[PaperField.TotalMarks]);
        Assert.Equal("2026-07-03", fields[PaperField.ExamDate]);
        Assert.Equal("2025-2026", fields[PaperField.Session]);
        Assert.Equal("PBTE Lahore", fields[PaperField.Board]);
        Assert.Equal("DAE Second Annual Examination, 2026", fields[PaperField.ExaminationName]);
        Assert.Equal("Attempt all parts.", fields[PaperField.Instructions]);
    }

    [Fact]
    public void Reads_the_subject_with_code_heading_of_PBTE_papers()
    {
        var fields = new PaperInterpreter().ReadFields(Text(
            "PUNJAB BOARD OF TECHNICAL EDUCATION, LAHORE",
            "ANNUAL EXAMINATION 2027",
            "DIPLOMA OF ASSOCIATE ENGINEER (DAE) / CIT",
            "TECHNOLOGY / TRADE: INFORMATION TECHNOLOGY",
            "SUBJECT WITH CODE: COMPUTER APPLICATIONS (CIT-214)",
            "DATE: 15-05-2027 ROLL NO:",
            "TIME ALLOWED: 3 HOURS MAXIMUM MARKS: 100",
            "PAPER: A NOTE: Attempt all sections as per instructions.",
            "SECTION - A (OBJECTIVE TYPE) - Marks: 20",
            "Q. No. 1: Choose the correct option.")).ToDictionary(f => f.Field);
        Assert.Equal("Computer Applications", fields[PaperField.SubjectName].Value);
        Assert.Equal(("CIT-214", 0.95), (fields[PaperField.SubjectCode].Value, fields[PaperField.SubjectCode].Confidence));
        Assert.Equal("Information", fields[PaperField.Technology].Value);
        Assert.Equal("2027-05-15", fields[PaperField.ExamDate].Value);
        Assert.Equal("A", fields[PaperField.PaperType].Value);
    }

    [Fact]
    public void Poorly_read_lines_lower_the_confidence_of_their_fields()
    {
        var fields = new PaperInterpreter().ReadFields(Text(0.6, Heading));
        Assert.All(fields, f => Assert.True(f.Confidence <= 0.6));
    }

    [Fact]
    public void Missing_details_are_left_out_rather_than_guessed()
    {
        var fields = new PaperInterpreter().ReadFields(Text("Some heading", "Another line", "Q.1 Explain Ohm's law. (5)"));
        Assert.DoesNotContain(fields, f => f.Field is PaperField.SubjectCode or PaperField.TotalMarks or PaperField.Duration or PaperField.ExamDate);
    }

    [Fact]
    public void Builds_parts_attempt_rules_marks_and_subquestions()
    {
        var parts = new PaperInterpreter().ReadQuestions(Text([.. Heading,
            "PART - I", "Attempt all questions. (3 x 5 = 15)", "1. Define a computer.", "2. What is RAM?", "3. Name two input devices.",
            "PART - II", "Attempt any TWO questions. Each question carries 30 marks.",
            "4. (a) Explain the parts of a CPU. (20)", "(b) Draw a block diagram of a computer. (10)",
            "5. Calculate the storage needed for 300 pages of 2 KB each. (30)",
            "OR",
            "6. Explain operating systems in detail. (30)",
            "7. Describe computer networks.",
            "P.T.O."]));
        Assert.Equal(["Part I", "Part II"], parts.Select(p => p.Title));
        Assert.Equal((15m, (int?)null), (parts[0].Marks, parts[0].AttemptCount));
        Assert.All(parts[0].Questions, q => Assert.Equal(5m, q.Marks));
        Assert.Equal(2, parts[1].AttemptCount);
        Assert.Equal(60m, parts[1].Marks);

        var four = parts[1].Questions[0];
        Assert.Equal(["a", "b"], four.Children.Select(c => c.Number));
        Assert.Equal([20m, 10m], four.Children.Select(c => c.Marks));
        Assert.Equal(AnswerType.Diagram, four.Children[1].AnswerType);
        Assert.Equal(AnswerType.Numerical, parts[1].Questions[1].AnswerType);
        Assert.NotNull(parts[1].Questions[1].ChoiceGroup);
        Assert.Equal(parts[1].Questions[1].ChoiceGroup, parts[1].Questions[2].ChoiceGroup);
        Assert.Equal(30m, parts[1].Questions[3].Marks);
        Assert.DoesNotContain("P.T.O", parts[1].Questions[3].Text);
    }

    [Fact]
    public void Doubtful_questions_are_flagged_for_review()
    {
        var parts = new PaperInterpreter().ReadQuestions(new DocumentText("test", [new TextPage(1, true, [
            new TextLine("Q.1 Explain the circuit shown in the figure. (5)", 0.97),
            new TextLine("Q.2 Find dy/dx if y = x² + 3x. (5)", 0.97),
            new TextLine("Q.4 Defne curent. (5)", 0.55),
            new TextLine("Q.5 State Ohm's law.", 0.97)])]));
        var questions = parts.Single().Questions;
        Assert.Contains("figure", questions[0].ReviewReason, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("formula", questions[1].ReviewReason, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("numbering goes from 2 to 4", questions[2].ReviewReason);
        Assert.Contains("certainty", questions[2].ReviewReason);
        Assert.Contains("no marks", questions[3].ReviewReason, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0m, questions[3].Marks);
    }

    [Fact]
    public void A_numbered_list_under_a_question_belongs_to_it()
    {
        var parts = new PaperInterpreter().ReadQuestions(Text("Section I", "Q.1 Write short answers to any FOUR of the following. 4X2=8",
            "1. Define a unit vector.", "2. Define torque.", "3. Define elasticity.", "4. Define power.", "5. Define work.",
            "Q.2 Explain the laws of motion. (8)"));
        var first = parts.Single().Questions[0];
        Assert.Equal(5, first.Children.Count);
        Assert.Equal(4, first.AttemptCount);
        Assert.All(first.Children, c => Assert.Equal(2m, c.Marks));
        Assert.Equal("2", parts.Single().Questions[1].Number);
    }
}
