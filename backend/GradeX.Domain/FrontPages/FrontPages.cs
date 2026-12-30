using GradeX.Domain.Common;

namespace GradeX.Domain.FrontPages;

/// <summary>
/// A scanned answer-sheet front page, kept on its own (user decision, 2026-12-30): not tied to an examination or a scanning batch.
/// <see cref="FrontPageStatus.Review"/> is the draft a person checks; <see cref="FrontPageStatus.Saved"/> is final and never changes.
/// </summary>
public enum FrontPageStatus { Review, Saved, Cancelled }

/// <summary>The details looked for on the front page. Only what can be read is filled in; nothing is guessed.</summary>
public enum FrontPageField
{
    Barcode, SerialNumber, RollNumber, RollNumberInWords, CandidateName, ExaminationName, ExamDate, SubjectName, SubjectCode, Technology, PaperType,
    CandidateSignature, SuperintendentSignature
}

/// <summary>Read: read with enough confidence. Unclear: read, but a person must check it. Missing: nothing could be read.</summary>
public enum FrontPageFieldState { Read, Unclear, Missing }

public class FrontPageScan : AuditableEntity
{
    /// <summary>FP-yyyy-nnnnn, given when the record is created.</summary>
    public string Number { get; set; } = string.Empty;
    public FrontPageStatus Status { get; set; } = FrontPageStatus.Review;

    public required string FileName { get; set; }
    public required string ContentType { get; set; }
    public long SizeBytes { get; set; }
    /// <summary>SHA-256 of the image: the same image cannot be open twice or saved again.</summary>
    public required string Sha256 { get; set; }
    /// <summary>Key of the encrypted image in document storage.</summary>
    public required string StorageKey { get; set; }

    /// <summary>The reader used, or null if reading failed.</summary>
    public string? Engine { get; set; }
    public string? ReadError { get; set; }
    public int ReadMilliseconds { get; set; }

    // The saved values that identify the answer book; set only on save, for duplicate checks and search.
    public string? Barcode { get; set; }
    public string? SerialNumber { get; set; }
    public string? RollNumber { get; set; }
    public string? SubjectCode { get; set; }
    /// <summary>The person saved it although another saved front page has the same roll number and subject (a different examination).</summary>
    public bool SameRollAndSubjectAccepted { get; set; }

    public DateTime? SavedAt { get; set; }
    public int? SavedBy { get; set; }
    public DateTime? CancelledAt { get; set; }
    public int? CancelledBy { get; set; }
    public string? CancelReason { get; set; }

    public List<FrontPageFieldValue> Fields { get; set; } = [];
}

/// <summary>One detail: what the reader found, how sure it was, and the value a person confirmed.</summary>
public class FrontPageFieldValue
{
    public int Id { get; set; }
    public int FrontPageScanId { get; set; }
    public FrontPageField Field { get; set; }
    /// <summary>As read from the image; never changed afterwards.</summary>
    public string? ExtractedValue { get; set; }
    /// <summary>0 to 1, or 0 when nothing was read.</summary>
    public double Confidence { get; set; }
    public FrontPageFieldState State { get; set; }
    /// <summary>Why the reader is sure or unsure, in plain words.</summary>
    public string? Evidence { get; set; }
    /// <summary>The value saved. Null when the detail is not on the page.</summary>
    public string? Value { get; set; }
    /// <summary>A person typed a different value from the one read.</summary>
    public bool Corrected { get; set; }
    /// <summary>A person ticked that an unclear value is right as read.</summary>
    public bool Checked { get; set; }
}
