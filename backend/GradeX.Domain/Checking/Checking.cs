using GradeX.Domain.Common;
using GradeX.Domain.FrontPages;

namespace GradeX.Domain.Checking;

/// <summary>
/// Reading: the server is reading the file. Review: the questions are read and a person confirms the unclear ones. Ready: it is the
/// checking reference for its subject. Replaced: a newer upload took its place; submissions already sent keep it.
/// </summary>
public enum CheckingPaperStatus { Reading, Review, Ready, Failed, Replaced }

/// <summary>
/// A question paper uploaded only as the reference for checking answers of one subject (user decision, 2026-12-30): no examination
/// form, no typed questions. Its questions are read on this server; the latest Ready one for a subject code and examination is used.
/// </summary>
public class CheckingQuestionPaper : AuditableEntity
{
    /// <summary>QP-yyyy-nnnnn.</summary>
    public string Number { get; set; } = string.Empty;
    public required string SubjectCode { get; set; }
    /// <summary>The examination written on the front page, so papers of different examinations of one subject stay apart. Null: any.</summary>
    public string? ExaminationName { get; set; }
    public int Version { get; set; } = 1;
    public CheckingPaperStatus Status { get; set; } = CheckingPaperStatus.Reading;

    public required string FileName { get; set; }
    public required string ContentType { get; set; }
    public long SizeBytes { get; set; }
    public int PageCount { get; set; }
    public required string Sha256 { get; set; }
    public required string StorageKey { get; set; }

    public string? Engine { get; set; }
    public string? ReadError { get; set; }
    public int ReadMilliseconds { get; set; }
    /// <summary>Instructions printed on the paper, such as "Attempt any five questions".</summary>
    public string? Instructions { get; set; }

    public DateTime? ReadyAt { get; set; }
    public int? ReadyBy { get; set; }
    public DateTime? ReplacedAt { get; set; }
    public int? ReplacedBy { get; set; }

    public List<CheckingQuestion> Questions { get; set; } = [];
}

/// <summary>One question to be marked, with its sub-parts in its text. The marks come from the paper; a person may correct them.</summary>
public class CheckingQuestion
{
    public int Id { get; set; }
    public int CheckingQuestionPaperId { get; set; }
    public int Sequence { get; set; }
    public required string Part { get; set; }
    /// <summary>"Attempt any N" of this part, when the paper says so: only the N best marks count.</summary>
    public int? PartAttemptCount { get; set; }
    public required string Number { get; set; }
    public required string Text { get; set; }
    public decimal Marks { get; set; }
    public double Confidence { get; set; }
    public string? ReviewReason { get; set; }
    /// <summary>A person confirmed this question against the paper. Needed when it was read with less than 85% confidence.</summary>
    public bool Checked { get; set; }
    /// <summary>A person changed the text or marks that were read.</summary>
    public bool Corrected { get; set; }
}

/// <summary>
/// Draft: pages are being added. Queued, Evaluating: with the AI. AiFailed: try again. Marked: AI marks are in and an Exam Admin checks
/// them. AwaitingApproval: checked and sent to a Super Admin. Approved: final and locked. Cancelled: started by mistake.
/// </summary>
public enum SubmissionStatus { Draft, Queued, Evaluating, AiFailed, Marked, AwaitingApproval, Approved, Cancelled }

/// <summary>
/// One candidate's answer book for one subject, started from a saved front page and identified by roll number and subject code
/// (user decision, 2026-12-30). Inside pages need no barcode: they are saved in order against this record.
/// </summary>
public class StudentAnswerSubmission : AuditableEntity
{
    /// <summary>SUB-yyyy-nnnnn. Reviewers see this number, never the roll number.</summary>
    public string Number { get; set; } = string.Empty;
    public SubmissionStatus Status { get; set; } = SubmissionStatus.Draft;

    public int FrontPageScanId { get; set; }
    public FrontPageScan FrontPage { get; set; } = null!;
    public required string RollNumber { get; set; }
    public required string SubjectCode { get; set; }
    public string? SubjectName { get; set; }
    public string? ExaminationName { get; set; }
    public string? PaperType { get; set; }

    /// <summary>The question paper the answers were checked against, fixed when they were sent to the AI.</summary>
    public int? QuestionPaperId { get; set; }
    public CheckingQuestionPaper? QuestionPaper { get; set; }

    public DateTime? SentAt { get; set; }
    public int? SentBy { get; set; }
    public int Runs { get; set; }
    public string? AiEngine { get; set; }
    public string? AiError { get; set; }
    public DateTime? EvaluatedAt { get; set; }
    public long InputTokens { get; set; }
    public long OutputTokens { get; set; }

    public DateTime? SubmittedAt { get; set; }
    public int? SubmittedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public int? ApprovedBy { get; set; }
    public decimal? FinalMarks { get; set; }
    public decimal? MaximumMarks { get; set; }
    public DateTime? CancelledAt { get; set; }
    public int? CancelledBy { get; set; }
    public string? CancelReason { get; set; }

    public List<SubmissionPage> Pages { get; set; } = [];
    public List<SubmissionAiMark> AiMarks { get; set; } = [];
    public List<SubmissionCheckedMark> CheckedMarks { get; set; } = [];
    public List<SubmissionDecision> Decisions { get; set; } = [];
}

/// <summary>An inside page, stored encrypted as a JPEG. PageNumber runs 2..N: page 1 is the front page.</summary>
public class SubmissionPage
{
    public int Id { get; set; }
    public int SubmissionId { get; set; }
    public int PageNumber { get; set; }
    public required string FileName { get; set; }
    /// <summary>The page within the uploaded file.</summary>
    public int FilePage { get; set; } = 1;
    public required string StorageKey { get; set; }
    public required string ThumbnailKey { get; set; }
    public required string Sha256 { get; set; }
    public DateTime UploadedAt { get; set; }
    public int UploadedBy { get; set; }
}

/// <summary>The AI's recommendation for one question in one run. Never changed: a new run adds new rows (PBTE rule 10).</summary>
public class SubmissionAiMark
{
    public int Id { get; set; }
    public int SubmissionId { get; set; }
    public int Run { get; set; }
    public int QuestionId { get; set; }
    public bool Answered { get; set; }
    public decimal Marks { get; set; }
    public decimal MaximumMarks { get; set; }
    public string? Transcript { get; set; }
    /// <summary>The pages the answer was found on, such as "3,4".</summary>
    public string? Pages { get; set; }
    public double ReadingConfidence { get; set; }
    public double MarkingConfidence { get; set; }
    public string? Reasoning { get; set; }
    public string? Feedback { get; set; }
    public string? ReviewReason { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>The mark an Exam Admin settled on after checking the AI's recommendation. A change needs a reason.</summary>
public class SubmissionCheckedMark
{
    public int Id { get; set; }
    public int SubmissionId { get; set; }
    public int QuestionId { get; set; }
    public decimal Marks { get; set; }
    public string? Reason { get; set; }
    public DateTime CheckedAt { get; set; }
    public int CheckedBy { get; set; }
}

public enum SubmissionDecisionType { Approved, SentBackForCorrection, SentBackForReevaluation }

/// <summary>A Super Admin's decision on the checked marks. Kept for ever, separately from the marks.</summary>
public class SubmissionDecision
{
    public int Id { get; set; }
    public int SubmissionId { get; set; }
    public SubmissionDecisionType Decision { get; set; }
    public string? Reason { get; set; }
    public decimal? Marks { get; set; }
    public DateTime DecidedAt { get; set; }
    public int DecidedBy { get; set; }
}
