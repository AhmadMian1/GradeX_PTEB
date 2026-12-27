using GradeX.Domain.Academics;
using GradeX.Domain.Common;
using GradeX.Domain.Identity;
using GradeX.Domain.Scanning;

namespace GradeX.Domain.Evaluation;

public enum EvaluationStatus { Queued, Running, Completed, Failed }
/// <summary>Submitted: approved by Physical Examination Control, final and locked. Rejected: sent back, kept as a record.</summary>
public enum MarkSheetStatus { InProgress, Submitted, Rejected }
/// <summary>NeedsReview: a person must look at it before it can be marked. Unreadable and NotAnAnswer are not sent for marking.</summary>
public enum ReadAnswerStatus { NeedsReview, Confirmed, Unreadable, NotAnAnswer }

/// <summary>A job of the AI queue: tried again when the service is busy, at most a few times.</summary>
public interface IQueuedJob
{
    EvaluationStatus Status { get; set; }
    int Attempts { get; set; }
    DateTime? NotBefore { get; set; }
    string? Error { get; set; }
    DateTime? StartedAt { get; set; }
    DateTime? CompletedAt { get; set; }
}

/// <summary>
/// One AI reading of an answer book: the handwriting written down and each answer tied to a question, without the answer
/// key. A person confirms the uncertain ties before the answers are marked. The newest reading is current.
/// </summary>
public class AnswerReading : IQueuedJob
{
    public int Id { get; set; }
    public int AnswerBookId { get; set; }
    public AnswerBook AnswerBook { get; set; } = null!;
    public EvaluationStatus Status { get; set; }
    public int Attempts { get; set; }
    /// <summary>A reading waiting to be tried again after the service was busy is not started before this time.</summary>
    public DateTime? NotBefore { get; set; }
    public int PaperVersionId { get; set; }
    public string? Engine { get; set; }
    public string? Error { get; set; }
    public long InputTokens { get; set; }
    public long OutputTokens { get; set; }
    public List<int> PagesSent { get; set; } = [];
    /// <summary>Pages kept on this server because their barcode could not be covered.</summary>
    public List<int> PagesWithheld { get; set; } = [];
    public int? RequestedBy { get; set; }
    public DateTime RequestedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    /// <summary>When the answers went on to be marked. By is null when that happened by itself, every tie being certain.</summary>
    public DateTime? SentForMarkingAt { get; set; }
    public int? SentForMarkingBy { get; set; }
    public ICollection<ReadAnswer> Answers { get; set; } = [];

    public bool IsActive => Status is EvaluationStatus.Queued or EvaluationStatus.Running;
}

/// <summary>
/// One piece of writing found in a book, with the question the AI tied it to. What the AI read is kept as it was; a
/// person's correction is stored beside it, and every change in <see cref="ReadAnswerChange"/>.
/// </summary>
public class ReadAnswer
{
    public int Id { get; set; }
    public int ReadingId { get; set; }
    /// <summary>Order in the book.</summary>
    public int Sequence { get; set; }
    /// <summary>Scan positions of the pages the writing is on; an answer may continue over several.</summary>
    public List<int> Pages { get; set; } = [];
    public required string Transcript { get; set; }
    public string? CorrectedTranscript { get; set; }
    public decimal ReadingConfidence { get; set; }
    public string? Note { get; set; }
    /// <summary>The question the AI tied the writing to; null when it found none.</summary>
    public int? SuggestedQuestionId { get; set; }
    public decimal MappingConfidence { get; set; }
    /// <summary>The question it counts for now.</summary>
    public int? QuestionId { get; set; }
    public Question? Question { get; set; }
    public ReadAnswerStatus Status { get; set; }
    /// <summary>Null while nobody has looked at it; an answer confirmed by itself has no reviewer.</summary>
    public int? ReviewedBy { get; set; }
    public DateTime? ReviewedAt { get; set; }

    public string Text => CorrectedTranscript ?? Transcript;
}

/// <summary>Append-only: one change a person made to a read answer.</summary>
public class ReadAnswerChange
{
    public int Id { get; set; }
    public int ReadAnswerId { get; set; }
    public int ChangedBy { get; set; }
    public DateTime ChangedAt { get; set; }
    public int? FromQuestionId { get; set; }
    public int? ToQuestionId { get; set; }
    public ReadAnswerStatus FromStatus { get; set; }
    public ReadAnswerStatus ToStatus { get; set; }
    public string? TranscriptBefore { get; set; }
    public string? TranscriptAfter { get; set; }
    public string? Reason { get; set; }
}

/// <summary>How evaluation behaves, set by an administrator. One row.</summary>
public class EvaluationSettings
{
    public const int SingletonId = 1;
    public const decimal DefaultReliableConfidence = 0.85m;

    public int Id { get; set; }
    /// <summary>Anything the AI is less certain of goes to a person.</summary>
    public decimal ReliableConfidence { get; set; } = DefaultReliableConfidence;
    /// <summary>Ties the AI is certain of are confirmed without a person; off, a person confirms every one.</summary>
    public bool AutoConfirmMappings { get; set; } = true;
    public int? UpdatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

/// <summary>
/// One AI marking of an answer book: marks recommended for the confirmed answers of a reading, from the approved answer key
/// and rubric. The newest run is current; older ones stay as history. Nothing here is a final mark.
/// </summary>
public class EvaluationRun : IQueuedJob
{
    public int Id { get; set; }
    public int AnswerBookId { get; set; }
    public AnswerBook AnswerBook { get; set; } = null!;
    /// <summary>The reading whose confirmed answers were marked. Null for runs that read and marked in one go.</summary>
    public int? ReadingId { get; set; }
    public AnswerReading? Reading { get; set; }
    public EvaluationStatus Status { get; set; }
    public int Attempts { get; set; }
    /// <summary>A run waiting to be tried again after the service was busy is not started before this time.</summary>
    public DateTime? NotBefore { get; set; }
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
    /// <summary>What the automated checks found once marking finished: pages the AI did not read, writing it could not read, and so on.</summary>
    public List<string> CheckProblems { get; set; } = [];
    /// <summary>True when the checks found nothing. Otherwise a person corrects the book or accepts the problems.</summary>
    public bool ChecksPassed { get; set; }
    /// <summary>Set when a person accepted what the automated checks found, so the book could go to Physical Examination Control.</summary>
    public int? ChecksAcceptedBy { get; set; }
    public DateTime? ChecksAcceptedAt { get; set; }
    public string? ChecksNote { get; set; }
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

/// <summary>
/// Physical Examination Control's check of one answer book: the final mark of each question. An Exam Admin checks the
/// marks; a Super Admin who gave none of them approves (Submitted: final) or rejects (the book goes back for correction).
/// Both decisions are locked by triggers. Reviewer: who started the check; DecidedBy: who approved or rejected it.
/// </summary>
public class MarkSheet : AuditableEntity
{
    public int AnswerBookId { get; set; }
    public AnswerBook AnswerBook { get; set; } = null!;
    public int ReviewerId { get; set; }
    public User Reviewer { get; set; } = null!;
    public int PaperVersionId { get; set; }
    public int RubricId { get; set; }
    public MarkSheetStatus Status { get; set; }
    /// <summary>Set on approval, after the attempt rules of the paper were applied.</summary>
    public decimal? TotalMarks { get; set; }
    public decimal MaximumMarks { get; set; }
    /// <summary>The reviewer's comment on approval; the reason on rejection.</summary>
    public string? Comment { get; set; }
    /// <summary>When the book was approved or rejected.</summary>
    public DateTime? SubmittedAt { get; set; }
    public int? DecidedBy { get; set; }
    public User? Decider { get; set; }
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
    /// <summary>Who gave the mark last. Null on marks from before 2026-12-26, when the reviewer of the sheet gave them all.</summary>
    public int? MarkedBy { get; set; }
}
