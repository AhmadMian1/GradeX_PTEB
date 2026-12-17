using GradeX.Domain.Common;

namespace GradeX.Domain.Academics;

public enum DocumentStatus { Draft, Approved, Superseded }

/// <summary>
/// Something that is drafted, approved and later replaced by a newer version. Approved and superseded versions are
/// never edited, so work that relied on them can always be traced back.
/// </summary>
public abstract class VersionedDocument : AuditableEntity
{
    public int VersionNumber { get; set; }
    public DocumentStatus Status { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public int? ApprovedBy { get; set; }
    /// <summary>Set whenever child rows change, so an edit and an approval at the same moment conflict instead of both succeeding.</summary>
    public DateTime? ContentUpdatedAt { get; set; }
}

/// <summary>A paper of a subject in an examination. Its content lives in <see cref="PaperVersion"/>.</summary>
public class Paper : AuditableEntity
{
    public int ExaminationId { get; set; }
    public Examination Examination { get; set; } = null!;
    public int SubjectId { get; set; }
    public Subject Subject { get; set; } = null!;
    public required string Title { get; set; }
    /// <summary>"A", "B" or another official type.</summary>
    public required string PaperType { get; set; }
    public DateOnly? ExamDate { get; set; }
    public TimeOnly? StartTime { get; set; }
    public int DurationMinutes { get; set; }
    public ICollection<PaperVersion> Versions { get; set; } = [];

    public bool OverlapsWith(Paper other)
    {
        if (ExamDate is null || ExamDate != other.ExamDate || StartTime is null || other.StartTime is null) return false;
        double start = StartTime.Value.ToTimeSpan().TotalMinutes, otherStart = other.StartTime.Value.ToTimeSpan().TotalMinutes;
        return start < otherStart + other.DurationMinutes && otherStart < start + DurationMinutes;
    }
}

public class PaperVersion : VersionedDocument
{
    public int PaperId { get; set; }
    public Paper Paper { get; set; } = null!;
    public decimal TotalMarks { get; set; }
    public string? Instructions { get; set; }
    public ICollection<PaperPart> Parts { get; set; } = [];
}

public class PaperPart : AuditableEntity
{
    public int PaperVersionId { get; set; }
    public PaperVersion PaperVersion { get; set; } = null!;
    public int SortOrder { get; set; }
    public required string Title { get; set; }
    public string? Instructions { get; set; }
    public decimal MaximumMarks { get; set; }
    /// <summary>How many questions to attempt. Null means all of them.</summary>
    public int? AttemptCount { get; set; }
    /// <summary>Every question of the part, including subquestions.</summary>
    public ICollection<Question> Questions { get; set; } = [];
}

public enum AnswerType { Short, Long, Numerical, Diagram }

public class Question : AuditableEntity
{
    public const int MaximumDepth = 3;

    public int PartId { get; set; }
    public PaperPart Part { get; set; } = null!;
    public int? ParentId { get; set; }
    public Question? Parent { get; set; }
    public int SortOrder { get; set; }
    /// <summary>As printed: "1", "a", "ii".</summary>
    public required string Number { get; set; }
    public required string Text { get; set; }
    public AnswerType AnswerType { get; set; }
    public decimal MaximumMarks { get; set; }
    /// <summary>Must be attempted even when the part offers a choice.</summary>
    public bool IsCompulsory { get; set; }
    /// <summary>Questions next to each other with the same label are alternatives: the candidate answers one of them.</summary>
    public string? ChoiceGroup { get; set; }
    /// <summary>How many subquestions to attempt. Null means all of them.</summary>
    public int? AttemptCount { get; set; }
    public ICollection<Question> Children { get; set; } = [];
}
