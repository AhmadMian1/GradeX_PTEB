using GradeX.Domain.Academics;
using GradeX.Domain.Common;
using GradeX.Domain.Identity;
using GradeX.Domain.Scanning;

namespace GradeX.Domain.Evaluation;

public enum EvaluationStatus { Queued, Running, Completed, Failed }
public enum MarkSheetStatus { InProgress, Submitted }

/// <summary>
/// One AI evaluation of an answer book: reading the answers, tying them to questions and recommending marks. The newest
/// run is current; older ones stay as history. Nothing here is a final mark.
/// </summary>
public class EvaluationRun
{
    public int Id { get; set; }
    public int AnswerBookId { get; set; }
    public AnswerBook AnswerBook { get; set; } = null!;
    public EvaluationStatus Status { get; set; }
    public int Attempts { get; set; }
    public int PaperVersionId { get; set; }
    /// <summary>The approved answer key and rubric the marks were recommended from.</summary>
    public int? AnswerKeyId { get; set; }
    public int? RubricId { get; set; }
    public string? Engine { get; set; }
    public string? Error { get; set; }
    public long InputTokens { get; set; }
    public long OutputTokens { get; set; }
    /// <summary>Scan positions of the pages sent for reading.</summary>
    public List<int> PagesSent { get; set; } = [];
    /// <summary>Pages kept on this server because their barcode could not be covered. The examiner reads them.</summary>
    public List<int> PagesWithheld { get; set; } = [];
    /// <summary>Writing that could not be tied to a question, as JSON: page, transcript and note.</summary>
    public string? Unmatched { get; set; }
    /// <summary>Null when queued by the system on hand-over.</summary>
    public int? RequestedBy { get; set; }
    public DateTime RequestedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public ICollection<MarkRecommendation> Recommendations { get; set; } = [];

    public bool IsActive => Status is EvaluationStatus.Queued or EvaluationStatus.Running;
}

/// <summary>Append-only: what the AI read and recommended for one question. The examiner's mark is kept apart.</summary>
public class MarkRecommendation
{
    /// <summary>Anything less certain is pointed out to the examiner.</summary>
    public const decimal ReliableConfidence = 0.85m;

    public int Id { get; set; }
    public int RunId { get; set; }
    public int QuestionId { get; set; }
    public Question Question { get; set; } = null!;
    /// <summary>False when no answer to the question was found.</summary>
    public bool IsAnswered { get; set; }
    /// <summary>Scan positions of the pages the answer is on; an answer may continue over several.</summary>
    public List<int> Pages { get; set; } = [];
    public string? Transcript { get; set; }
    public decimal RecommendedMarks { get; set; }
    public decimal MaximumMarks { get; set; }
    public decimal ReadingConfidence { get; set; }
    public decimal MappingConfidence { get; set; }
    public decimal MarkingConfidence { get; set; }
    /// <summary>The marks for each rubric criterion with the reason, as JSON.</summary>
    public required string Criteria { get; set; }
    public string? Reasoning { get; set; }
    public string? Feedback { get; set; }
    public bool NeedsReview { get; set; }
    public string? ReviewReason { get; set; }
}

/// <summary>The examiner's marks for one answer book. Locked once submitted; moderation is recorded separately.</summary>
public class MarkSheet : AuditableEntity
{
    public int AnswerBookId { get; set; }
    public AnswerBook AnswerBook { get; set; } = null!;
    public int ExaminerId { get; set; }
    public User Examiner { get; set; } = null!;
    public int PaperVersionId { get; set; }
    public int RubricId { get; set; }
    public MarkSheetStatus Status { get; set; }
    /// <summary>Set on submission, after the attempt rules of the paper were applied.</summary>
    public decimal? TotalMarks { get; set; }
    public decimal MaximumMarks { get; set; }
    public string? Comment { get; set; }
    public DateTime? SubmittedAt { get; set; }
    /// <summary>Set with every mark, so a mark and a submission at the same moment conflict.</summary>
    public DateTime? MarksUpdatedAt { get; set; }
    public ICollection<ExaminerMark> Marks { get; set; } = [];
}

/// <summary>The mark an examiner gave one question, with a reason when it differs from the recommendation.</summary>
public class ExaminerMark
{
    public int Id { get; set; }
    public int MarkSheetId { get; set; }
    public int QuestionId { get; set; }
    public Question Question { get; set; } = null!;
    /// <summary>The recommendation the examiner had in front of them, if there was one.</summary>
    public int? RecommendationId { get; set; }
    public MarkRecommendation? Recommendation { get; set; }
    public decimal Marks { get; set; }
    public string? Reason { get; set; }
    /// <summary>Feedback for the student.</summary>
    public string? Feedback { get; set; }
    /// <summary>Whether the mark counts towards the total under the attempt rules. Set on submission.</summary>
    public bool? Counts { get; set; }
    public DateTime MarkedAt { get; set; }
}
