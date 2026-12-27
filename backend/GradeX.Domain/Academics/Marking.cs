using GradeX.Domain.Common;
using GradeX.Domain.Identity;

namespace GradeX.Domain.Academics;

/// <summary>A version of the official answers to one paper version.</summary>
public class AnswerKey : VersionedDocument
{
    public int PaperVersionId { get; set; }
    public PaperVersion PaperVersion { get; set; } = null!;
    public ICollection<AnswerKeyItem> Items { get; set; } = [];
}

public class AnswerKeyItem : AuditableEntity
{
    public int AnswerKeyId { get; set; }
    public AnswerKey AnswerKey { get; set; } = null!;
    public int QuestionId { get; set; }
    public Question Question { get; set; } = null!;
    public required string ModelAnswer { get; set; }
    public List<string> AcceptedAlternatives { get; set; } = [];
    public List<string> KeyPoints { get; set; } = [];
    public decimal? NumericalAnswer { get; set; }
    public string? Unit { get; set; }
    /// <summary>Worked steps of a numerical solution.</summary>
    public string? Solution { get; set; }
    /// <summary>What a correct diagram or technical drawing must show.</summary>
    public string? DiagramRequirements { get; set; }
    /// <summary>Which incomplete answers still earn marks.</summary>
    public string? PartialMarks { get; set; }

    /// <summary>What is missing for a question of this type, or null.</summary>
    public static string? FindIssue(Question question, AnswerKeyItem? item) => item switch
    {
        null => "has no answer",
        _ when question.AnswerType == AnswerType.Numerical && item.NumericalAnswer is null => "needs a numerical answer",
        _ when question.AnswerType == AnswerType.Diagram && item.DiagramRequirements is null => "needs the diagram requirements",
        _ => null
    };
}

public enum AnswerKeyFileStatus { Queued, Processing, NeedsReview, Failed }

/// <summary>
/// The official answers uploaded as a PDF or images, kept encrypted and read on this server. Reading only suggests an
/// answer per question; a person checks each one before it is used in the draft key.
/// </summary>
public class AnswerKeyFile : AuditableEntity
{
    public int AnswerKeyId { get; set; }
    public AnswerKey AnswerKey { get; set; } = null!;
    public required string FileName { get; set; }
    public required string ContentType { get; set; }
    public long SizeBytes { get; set; }
    public int PageCount { get; set; }
    /// <summary>Fingerprint of the original file, hex encoded.</summary>
    public required string Sha256 { get; set; }
    public required string StorageKey { get; set; }
    public AnswerKeyFileStatus Status { get; set; }
    public string? Error { get; set; }
    public string? Engine { get; set; }
    public decimal? MeanConfidence { get; set; }
    public DateTime? ReadAt { get; set; }
    public ICollection<AnswerKeySuggestion> Suggestions { get; set; } = [];
}

/// <summary>What the uploaded file says for one question. Confidence is 0 to 1; below 0.85 a person must look at it before it is used.</summary>
public class AnswerKeySuggestion
{
    public const decimal ReviewBelow = 0.85m;

    public int Id { get; set; }
    public int FileId { get; set; }
    public AnswerKeyFile File { get; set; } = null!;
    public int QuestionId { get; set; }
    public Question Question { get; set; } = null!;
    public required string Text { get; set; }
    public decimal? NumericalAnswer { get; set; }
    public string? Unit { get; set; }
    public decimal Confidence { get; set; }
    public int? Page { get; set; }
    /// <summary>Why the reading is unsure, for the person checking it.</summary>
    public string? Note { get; set; }
    public DateTime? UsedAt { get; set; }
    public int? UsedBy { get; set; }
}

/// <summary>A version of the marking rules of one paper version. AI evaluation may use only an approved one.</summary>
public class MarkingRubric : VersionedDocument
{
    public int PaperVersionId { get; set; }
    public PaperVersion PaperVersion { get; set; } = null!;
    /// <summary>Subject-specific rules that apply to the whole paper.</summary>
    public string? Instructions { get; set; }
    public ICollection<RubricItem> Items { get; set; } = [];
}

public enum ToleranceType { Absolute, Percent }

public class RubricItem : AuditableEntity
{
    public int RubricId { get; set; }
    public MarkingRubric Rubric { get; set; } = null!;
    public int QuestionId { get; set; }
    public Question Question { get; set; } = null!;
    public string? PartialMarkingRules { get; set; }
    /// <summary>When an answer earns nothing at all.</summary>
    public string? ZeroMarkConditions { get; set; }
    public List<string> AlternativeMethods { get; set; } = [];
    public List<string> CommonMistakes { get; set; } = [];
    public decimal? NumericalTolerance { get; set; }
    public ToleranceType ToleranceType { get; set; }
    public ICollection<RubricPoint> Points { get; set; } = [];
    public DateTime? PointsUpdatedAt { get; set; }

    public static string? FindIssue(Question question, RubricItem? item)
    {
        if (item is null || item.Points.Count == 0) return "has no marking points";
        var sum = item.Points.Sum(p => p.Marks);
        if (sum != question.MaximumMarks) return $"has points worth {sum:0.##} marks, but carries {question.MaximumMarks:0.##}";
        if (question.AnswerType == AnswerType.Numerical && item.NumericalTolerance is null) return "needs a numerical tolerance (0 for exact answers)";
        return null;
    }
}

public class RubricPoint
{
    public int Id { get; set; }
    public int RubricItemId { get; set; }
    public RubricItem RubricItem { get; set; } = null!;
    public int SortOrder { get; set; }
    /// <summary>The criterion being assessed.</summary>
    public required string Description { get; set; }
    /// <summary>What the answer must show to meet it.</summary>
    public string? Evidence { get; set; }
    public decimal Marks { get; set; }
    /// <summary>False means full marks or none for this criterion.</summary>
    public bool AllowsPartial { get; set; }
}

public enum AssignmentStatus { Assigned, InProgress, Completed, Cancelled }

/// <summary>An examiner's share of one paper. The paper version fixes the examination and subject.</summary>
public class ExaminerAssignment : AuditableEntity
{
    public int ExaminerId { get; set; }
    public User Examiner { get; set; } = null!;
    public int PaperVersionId { get; set; }
    public PaperVersion PaperVersion { get; set; } = null!;
    /// <summary>The most answer books this examiner may be given.</summary>
    public int Workload { get; set; }
    public DateOnly AssignedOn { get; set; }
    public AssignmentStatus Status { get; set; }
    public DateTime? LastAllocatedAt { get; set; }
    public ICollection<AnswerBookAllocation> Allocations { get; set; } = [];

    public bool CanMoveTo(AssignmentStatus next) => (Status, next) switch
    {
        (AssignmentStatus.Assigned, AssignmentStatus.InProgress or AssignmentStatus.Cancelled) => true,
        (AssignmentStatus.InProgress, AssignmentStatus.Completed or AssignmentStatus.Cancelled) => true,
        _ => false
    };
}

/// <summary>One candidate's answer book for one paper, given to one examiner. Each subject is allocated independently.</summary>
public class AnswerBookAllocation
{
    public int Id { get; set; }
    public int AssignmentId { get; set; }
    public ExaminerAssignment Assignment { get; set; } = null!;
    public int RegistrationSubjectId { get; set; }
    public RegistrationSubject RegistrationSubject { get; set; } = null!;
    public int PaperId { get; set; }
    public Paper Paper { get; set; } = null!;
    public DateTime AllocatedAt { get; set; }
    public int? AllocatedBy { get; set; }
}
