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

/// <summary>
/// What the reader gets: the questions without their answers, so the answer key cannot colour what is read. It holds no
/// name, roll number, registration or barcode.
/// </summary>
public sealed record ReadingRequest(string Subject, string? PaperInstructions, IReadOnlyList<EvaluationQuestion> Questions, IReadOnlyList<EvaluationPage> Pages);

/// <summary>A piece of writing as read. Ref is null when it could not be tied to a question. Confidences are 0 to 1.</summary>
public sealed record ReadResult(string? Ref, IReadOnlyList<int> Pages, string Transcript, double ReadingConfidence, double MappingConfidence, string? Note);

public sealed record ReadingResult(string Engine, IReadOnlyList<ReadResult> Answers, long InputTokens, long OutputTokens);

/// <summary>A confirmed answer to mark: every piece tied to the question, joined.</summary>
public sealed record AnswerToMark(string Ref, IReadOnlyList<int> Pages, string Transcript, string? Note);

/// <summary>What the marker gets: the approved answers and rubric, the confirmed answers and the pages they are on. No identity.</summary>
/// <param name="WithoutKey">No approved answer key or rubric exists (three-step checking flow): the marker judges each answer from the question and its marks alone.</param>
public sealed record MarkingRequest(string Subject, string? RubricInstructions, IReadOnlyList<EvaluationQuestion> Questions, IReadOnlyList<AnswerToMark> Answers,
    IReadOnlyList<EvaluationPage> Pages, bool WithoutKey = false);

public sealed record CriterionMark(int Criterion, decimal Marks, string Reason);

public sealed record MarkResult(string Ref, IReadOnlyList<CriterionMark> Criteria, double Confidence, string Reasoning, string Feedback, string? ReviewReason);

public sealed record MarkingResult(string Engine, IReadOnlyList<MarkResult> Answers, long InputTokens, long OutputTokens);

/// <summary>
/// One answer as read and marked, put together for <c>RecommendationRules</c>. CheckedByPerson: a person confirmed the
/// question it belongs to and the text, so the AI's doubts about reading and tying it no longer apply.
/// </summary>
public sealed record EvaluatedAnswer(string Ref, IReadOnlyList<int> Pages, string Transcript, double ReadingConfidence, double MappingConfidence, string? ReadingNote,
    IReadOnlyList<CriterionMark> Criteria, double MarkingConfidence, string Reasoning, string Feedback, string? ReviewReason, bool CheckedByPerson = false);

/// <summary>
/// Reads handwritten answers and ties them to questions, then recommends marks for the answers a person or the confidence
/// rule confirmed. Recommendations only: the examiner decides. Throws a <see cref="BusinessRuleException"/> whose message
/// can be shown when the service cannot do it, or a <see cref="ServiceBusyException"/> when trying again later may work.
/// </summary>
public interface IAnswerEvaluator
{
    /// <summary>False until the service has been set up; books are then marked by the examiner alone.</summary>
    bool IsConfigured { get; }
    /// <summary>Books are read as soon as they are handed over, without anyone asking.</summary>
    bool IsAutomatic { get; }
    Task<ReadingResult> ReadAsync(ReadingRequest request, CancellationToken ct);
    Task<MarkingResult> MarkAsync(MarkingRequest request, CancellationToken ct);
}

/// <summary>Wakes the background worker that evaluates answer books.</summary>
public interface IEvaluationQueue
{
    void Notify();
}

/// <summary>A stored answer page and its thumbnail, as JPEG. LooksLikeInsidePage is false when the page looks like a front page.</summary>
public sealed record PreparedPage(byte[] Jpeg, byte[] Thumbnail, bool LooksLikeInsidePage);

/// <summary>Prepares uploaded answer pages (images or a PDF) for storing, on this server only.</summary>
public interface IAnswerPageImages
{
    int MaximumPages { get; }
    /// <summary>Recognizes a PDF, JPG or PNG from its content. Throws a <see cref="BusinessRuleException"/> for anything unusable.</summary>
    DocumentInfo Inspect(byte[] content);
    PreparedPage Prepare(ScanPageSource page);
}

/// <summary>Wakes the background workers of the three-step checking flow: one reads question papers, one has answers marked.</summary>
public interface ICheckingPaperQueue { void Notify(); }
public interface ICheckingQueue { void Notify(); }
