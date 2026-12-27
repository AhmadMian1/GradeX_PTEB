using GradeX.Domain.Academics;
using GradeX.Domain.Common;
using GradeX.Domain.Evaluation;
using GradeX.Domain.Identity;
using GradeX.Domain.Scanning;

namespace GradeX.Domain.Results;

// Phase 5 (stages 5.1 to 5.3): candidate results compiled only from marks a Super Admin approved in Physical Examination
// Control (MarkSheets with Status Submitted). Nothing here copies candidate, subject or examination records: every row
// points at the registration, the registered subject and the approved mark sheet it came from. Pass, fail and grades
// wait for the official PBTE rules (stage 5.4); until then a result has marks and a percentage only.

/// <summary>Draft: compiled and open to recompilation. Discarded: kept as a record, never used.</summary>
public enum ResultBatchStatus { Draft, Discarded }

/// <summary>Complete: every registered subject has approved marks for its full maximum. Pending: some are still being evaluated. Exception: something is wrong.</summary>
public enum CandidateResultStatus { Complete, Pending, Exception }

/// <summary>
/// Approved: approved marks for the subject's full maximum. Pending: an answer book exists but its marks are not approved
/// yet. Missing: no answer book. Incomplete: the approved paper is worth less than the subject (practical or other marks
/// are not in GradeX yet, user decision 2026-12-26). Duplicate: more than one approved paper. Invalid: the source does not
/// fit this subject or examination.
/// </summary>
public enum SubjectResultStatus { Approved, Pending, Missing, Incomplete, Duplicate, Invalid }

public enum ResultExceptionCategory
{
    MissingSubjectMarks, PendingEvaluation, UnapprovedSubjectResult, DuplicateResult, InvalidRegistration, IncorrectMaximumMarks,
    MarksExceedMaximum, IncompleteRegistration, MissingComponent, CalculationMismatch
}

/// <summary>One compilation of candidate results for an examination, or one technology of it.</summary>
public class ResultBatch : AuditableEntity
{
    /// <summary>RES-yyyy-nnnnn, unique.</summary>
    public string Number { get; set; } = "";
    public int ExaminationId { get; set; }
    public Examination Examination { get; set; } = null!;
    /// <summary>Null: every technology of the examination.</summary>
    public int? TechnologyId { get; set; }
    public Technology? Technology { get; set; }
    public ResultBatchStatus Status { get; set; }
    public DateTime CompiledAt { get; set; }
    public int CompiledBy { get; set; }
    public User Compiler { get; set; } = null!;
    public int Candidates { get; set; }
    public int Completed { get; set; }
    /// <summary>Set by the newest validation run; approval (stage 5.5) needs true.</summary>
    public bool? ValidationPassed { get; set; }
    public DateTime? ValidatedAt { get; set; }
    public string? DiscardReason { get; set; }
    public ICollection<CandidateResult> Results { get; set; } = [];
}

/// <summary>The result of one registration in one batch.</summary>
public class CandidateResult
{
    public int Id { get; set; }
    public int BatchId { get; set; }
    public ResultBatch Batch { get; set; } = null!;
    public int RegistrationId { get; set; }
    public ExamRegistration Registration { get; set; } = null!;
    public CandidateResultStatus Status { get; set; }
    /// <summary>Null until every subject has approved marks for its full maximum.</summary>
    public decimal? ObtainedMarks { get; set; }
    public decimal MaximumMarks { get; set; }
    /// <summary>Obtained ÷ maximum × 100, kept to four places. Official rounding comes with the PBTE rules.</summary>
    public decimal? Percentage { get; set; }
    public DateTime CompiledAt { get; set; }
    public ICollection<CandidateSubjectResult> Subjects { get; set; } = [];
}

/// <summary>One registered subject of a candidate result, with the approved mark sheet it was taken from.</summary>
public class CandidateSubjectResult
{
    public int Id { get; set; }
    public int CandidateResultId { get; set; }
    public int RegistrationSubjectId { get; set; }
    public RegistrationSubject RegistrationSubject { get; set; } = null!;
    public int ExaminationSubjectId { get; set; }
    public ExaminationSubject ExaminationSubject { get; set; } = null!;
    public SubjectResultStatus Status { get; set; }
    /// <summary>The approved mark sheet (Phase 4 source). Null when none is approved, or when there is more than one.</summary>
    public int? MarkSheetId { get; set; }
    public MarkSheet? MarkSheet { get; set; }
    public int? AnswerBookId { get; set; }
    public AnswerBook? AnswerBook { get; set; }
    public decimal? ObtainedMarks { get; set; }
    public decimal? PaperMaximumMarks { get; set; }
    /// <summary>The subject's maximum in this examination, when compiled.</summary>
    public decimal MaximumMarks { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public int? ApprovedBy { get; set; }
    public string? Note { get; set; }
}

/// <summary>One run of the validation checks over a batch. Its exceptions are what was found then.</summary>
public class ResultValidationRun
{
    public int Id { get; set; }
    public int BatchId { get; set; }
    public ResultBatch Batch { get; set; } = null!;
    public DateTime RunAt { get; set; }
    public int RunBy { get; set; }
    public bool Passed { get; set; }
    /// <summary>JSON: each check with the records it looked at and how many failed.</summary>
    public string Checks { get; set; } = "[]";
    public ICollection<ResultValidationException> Exceptions { get; set; } = [];
}

/// <summary>
/// What one check found. CandidateResultId and SubjectResultId point at the rows as they were in that run; a recompiled
/// candidate gets new rows, so they are plain references and the roll number is kept with the finding.
/// </summary>
public class ResultValidationException
{
    public int Id { get; set; }
    public int RunId { get; set; }
    public int? CandidateResultId { get; set; }
    public int? SubjectResultId { get; set; }
    public string? RollNumber { get; set; }
    public string? SubjectCode { get; set; }
    public ResultExceptionCategory Category { get; set; }
    /// <summary>The check that found it.</summary>
    public string Check { get; set; } = "";
    public string Message { get; set; } = "";
}
