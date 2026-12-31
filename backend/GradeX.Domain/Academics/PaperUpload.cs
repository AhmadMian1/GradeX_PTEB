using GradeX.Domain.Common;

namespace GradeX.Domain.Academics;

public enum PaperUploadStatus { Queued, Processing, NeedsReview, Failed, Verified, Discarded }

/// <summary>
/// An official question paper as received. The file itself is kept encrypted outside the database. Its details become
/// records only after someone has checked them.
/// </summary>
public class PaperUpload : AuditableEntity
{
    public required string FileName { get; set; }
    public required string ContentType { get; set; }
    public long SizeBytes { get; set; }
    public int PageCount { get; set; }
    /// <summary>Fingerprint of the original file, hex encoded.</summary>
    public required string Sha256 { get; set; }
    public required string StorageKey { get; set; }
    public PaperUploadStatus Status { get; set; }
    public string? Error { get; set; }
    /// <summary>The existing paper this file was uploaded for, when known beforehand.</summary>
    public int? PaperId { get; set; }
    public Paper? Paper { get; set; }
    public DateTime? VerifiedAt { get; set; }
    public int? VerifiedBy { get; set; }
    /// <summary>Set whenever the fields change, so two people editing the form conflict instead of overwriting each other.</summary>
    public DateTime? FieldsUpdatedAt { get; set; }
    public ICollection<PaperUploadField> Fields { get; set; } = [];
    public ICollection<PaperFieldChange> Changes { get; set; } = [];
    public ICollection<PaperExtraction> Extractions { get; set; } = [];

    public bool CanEdit => Status is PaperUploadStatus.NeedsReview or PaperUploadStatus.Failed;
}

/// <summary>The examination details printed on a question paper, in form order.</summary>
public enum PaperField
{
    ExaminationName, Session, ExamDate, StartTime, Programme, Board, Technology, SubjectName, SubjectCode,
    PaperType, Duration, TotalMarks, Centres, Instructions,
    /// <summary>Not printed on papers: asked only for a subject that is not in the official records yet.</summary>
    PassingMarks
}

/// <summary>The current value of one form field next to what was read from the paper.</summary>
public class PaperUploadField
{
    /// <summary>Anything read with less certainty must be confirmed by a person.</summary>
    public const decimal ReliableConfidence = 0.85m;

    public int Id { get; set; }
    public int PaperUploadId { get; set; }
    public PaperField Field { get; set; }
    public string? Value { get; set; }
    public string? ExtractedValue { get; set; }
    /// <summary>0 to 1. Null when nothing was read.</summary>
    public decimal? Confidence { get; set; }
    public int? Page { get; set; }
    /// <summary>The line it was read from, or where else the suggestion came from.</summary>
    public string? Evidence { get; set; }
    /// <summary>A person typed or ticked this value.</summary>
    public bool IsConfirmed { get; set; }

    public bool NeedsReview => !IsConfirmed && (Value is null || Confidence is null or < ReliableConfidence);
}

public enum PaperFieldChangeType { Extracted, Edited, Confirmed }

/// <summary>Append-only: every value a field has had, and who or what set it.</summary>
public class PaperFieldChange
{
    public int Id { get; set; }
    public int PaperUploadId { get; set; }
    public PaperField Field { get; set; }
    public PaperFieldChangeType Type { get; set; }
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public decimal? Confidence { get; set; }
    /// <summary>Null when the system read the value from the paper.</summary>
    public int? UserId { get; set; }
    public DateTime OccurredAt { get; set; }
}

public enum ExtractionStatus { Queued, Processing, Completed, Failed }

/// <summary>One reading of the file. Kept with its text, so later corrections can be traced to what was read.</summary>
public class PaperExtraction
{
    public int Id { get; set; }
    public int PaperUploadId { get; set; }
    public PaperUpload PaperUpload { get; set; } = null!;
    public ExtractionStatus Status { get; set; }
    public string? Engine { get; set; }
    public string? Error { get; set; }
    public DateTime RequestedAt { get; set; }
    public int? RequestedBy { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public decimal? MeanConfidence { get; set; }
    /// <summary>The recognized pages and lines as JSON.</summary>
    public string? Text { get; set; }
}
