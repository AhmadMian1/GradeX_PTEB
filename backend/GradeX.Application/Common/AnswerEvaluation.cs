using GradeX.Domain.Academics;

namespace GradeX.Application.Common;

/// <summary>An inside page made ready to leave this server: upright, with its barcode and serial number painted over.</summary>
public interface IAnonymousPageRenderer
{
    /// <summary>
    /// Returns a JPEG without barcodes, or null when the page must stay here because its barcode could not be found and
    /// covered. <paramref name="expectBarcode"/>: this booklet prints barcodes on its pages.
    /// </summary>
    byte[]? Render(ScanPageSource page, int rotationDegrees, bool expectBarcode);
    /// <summary>Only the ruled lines under "Start writing here" on the cover, for the examiner. Null when the cover print cannot be found.</summary>
    byte[]? RenderCoverWriting(ScanPageSource cover, int rotationDegrees);
}

public sealed record EvaluationCriterion(string Description, string? Evidence, decimal Marks, bool AllowsPartial);

/// <summary>One question with its approved answer and marking rules. Ref is what the answer refers to it by.</summary>
public sealed record EvaluationQuestion(string Ref, string Part, string Number, string Text, AnswerType AnswerType, decimal MaximumMarks,
    string? ModelAnswer, IReadOnlyList<string> AcceptedAlternatives, IReadOnlyList<string> KeyPoints, string? NumericalAnswer, string? Solution, string? DiagramRequirements,
    IReadOnlyList<EvaluationCriterion> Criteria, string? PartialMarkingRules, string? ZeroMarkConditions, IReadOnlyList<string> AlternativeMethods,
    IReadOnlyList<string> CommonMistakes, string? Tolerance);

public sealed record EvaluationPage(int Number, byte[] Jpeg);

/// <summary>What the evaluator gets. It holds no name, roll number, registration or barcode.</summary>
public sealed record EvaluationRequest(string Subject, string? PaperInstructions, string? RubricInstructions, IReadOnlyList<EvaluationQuestion> Questions,
    IReadOnlyList<EvaluationPage> Pages);

public sealed record CriterionMark(int Criterion, decimal Marks, string Reason);

/// <summary>One answer as read and marked. Confidences are 0 to 1.</summary>
public sealed record EvaluatedAnswer(string Ref, IReadOnlyList<int> Pages, string Transcript, double ReadingConfidence, double MappingConfidence, string? ReadingNote,
    IReadOnlyList<CriterionMark> Criteria, double MarkingConfidence, string Reasoning, string Feedback, string? ReviewReason);

/// <summary>Writing that could not be tied to a question.</summary>
public sealed record UnmatchedWriting(int Page, string Transcript, string Note);

public sealed record EvaluationResult(string Engine, IReadOnlyList<EvaluatedAnswer> Answers, IReadOnlyList<UnmatchedWriting> Unmatched, long InputTokens, long OutputTokens);

/// <summary>
/// Reads handwritten answers, ties them to questions and recommends marks. Recommendations only: the examiner decides.
/// Throws a <see cref="BusinessRuleException"/> whose message can be shown when the service cannot do it.
/// </summary>
public interface IAnswerEvaluator
{
    /// <summary>False until the service has been set up; books are then marked by the examiner alone.</summary>
    bool IsConfigured { get; }
    /// <summary>Books are evaluated as soon as they are handed over, without anyone asking.</summary>
    bool IsAutomatic { get; }
    Task<EvaluationResult> EvaluateAsync(EvaluationRequest request, CancellationToken ct);
}

/// <summary>Wakes the background worker that evaluates answer books.</summary>
public interface IEvaluationQueue
{
    void Notify();
}
