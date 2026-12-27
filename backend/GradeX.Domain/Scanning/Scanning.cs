using GradeX.Domain.Academics;
using GradeX.Domain.Common;
using GradeX.Domain.Identity;

namespace GradeX.Domain.Scanning;

/// <summary>
/// A stack of answer books of one paper, scanned together at one centre. The examination, subject, paper type and date
/// come from the paper, so a batch can only be made for what Phase 2 configured.
/// </summary>
public class ScanningBatch : AuditableEntity
{
    public required string BatchNumber { get; set; }
    public int ExaminationId { get; set; }
    public Examination Examination { get; set; } = null!;
    public int PaperId { get; set; }
    public Paper Paper { get; set; } = null!;
    /// <summary>Set when the batch holds books of one technology only.</summary>
    public int? TechnologyId { get; set; }
    public Technology? Technology { get; set; }
    public string? Centre { get; set; }
    public DateOnly ScanDate { get; set; }
    public int OperatorId { get; set; }
    public User Operator { get; set; } = null!;
    public string? Description { get; set; }
    public BatchStatus Status { get; set; }
    public DateTime? OpenedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    public int? ClosedBy { get; set; }
    public ICollection<ScannedFile> Files { get; set; } = [];
    public ICollection<AnswerBook> AnswerBooks { get; set; } = [];
}

/// <summary>
/// An uploaded scan, kept unchanged and encrypted, or some pages of one. Several rows may share one stored file: each page of
/// a stack of first pages starts its own book, and each page of a pile of answer pages joins the book its barcode names.
/// </summary>
public class ScannedFile : AuditableEntity
{
    public ScannedFileKind Kind { get; set; }
    /// <summary>The first page of the stored file this row covers. Pages count from 1.</summary>
    public int FromPage { get; set; } = 1;
    /// <summary>The pile this page was sorted out of.</summary>
    public int? SourceFileId { get; set; }
    public ScannedFile? SourceFile { get; set; }
    /// <summary>The barcode read on a sorted page, as decoded.</summary>
    public string? PageBarcode { get; set; }
    /// <summary>The page number after the serial in that barcode.</summary>
    public int? PageNumber { get; set; }
    public int BatchId { get; set; }
    public ScanningBatch Batch { get; set; } = null!;
    public int? AnswerBookId { get; set; }
    public AnswerBook? AnswerBook { get; set; }
    /// <summary>Order of an image within its answer book.</summary>
    public int Position { get; set; }
    public required string FileName { get; set; }
    public required string ContentType { get; set; }
    public long SizeBytes { get; set; }
    public int PageCount { get; set; }
    /// <summary>Fingerprint of the original file, hex encoded. The same file cannot be uploaded twice.</summary>
    public required string Sha256 { get; set; }
    public required string StorageKey { get; set; }
    public ScannedFileStatus Status { get; set; }
    public string? Error { get; set; }
}

/// <summary>
/// The digital answer book: one physical book, its barcode, the candidate and paper it belongs to, and its pages.
/// Approved books are handed to evaluation; nothing here is a mark.
/// </summary>
public class AnswerBook : AuditableEntity
{
    public required string Code { get; set; }
    public int BatchId { get; set; }
    public ScanningBatch Batch { get; set; } = null!;
    public int ExaminationId { get; set; }
    public int PaperId { get; set; }
    public Paper Paper { get; set; } = null!;
    public AnswerBookStatus Status { get; set; }
    /// <summary>Why the book is held, in plain words.</summary>
    public string? StatusReason { get; set; }

    public string? BarcodeSerial { get; set; }
    /// <summary>The inventory entry of an accepted barcode. One active book per barcode, enforced by a unique index.</summary>
    public int? BarcodeInventoryId { get; set; }
    public BarcodeInventoryItem? BarcodeInventory { get; set; }
    public BarcodeValidation? BarcodeValidation { get; set; }

    public string? RollNumber { get; set; }
    public int? RegistrationId { get; set; }
    public ExamRegistration? Registration { get; set; }
    public int? CandidateId { get; set; }
    public Candidate? Candidate { get; set; }
    /// <summary>The subject registration this book answers. One active book per candidate and subject.</summary>
    public int? RegistrationSubjectId { get; set; }
    public RegistrationSubject? RegistrationSubject { get; set; }
    public int? PaperVersionId { get; set; }
    public PaperVersion? PaperVersion { get; set; }

    public int PageCount { get; set; }
    public int WrittenPages { get; set; }
    public int BlankPages { get; set; }
    /// <summary>Pages whose classification still needs a person.</summary>
    public int UnaccountedPages { get; set; }
    public InventoryStatus InventoryStatus { get; set; } = InventoryStatus.Uncertain;
    public string? InventoryNote { get; set; }

    public DateTime? ProcessedAt { get; set; }
    public DateTime? VerifiedAt { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public int? ApprovedBy { get; set; }
    public DateTime? ReadyAt { get; set; }
    public DateTime? RejectedAt { get; set; }
    public int? RejectedBy { get; set; }

    public ICollection<ScannedFile> Files { get; set; } = [];
    public ICollection<AnswerBookPage> Pages { get; set; } = [];
    public ICollection<AnswerBookBarcode> Barcodes { get; set; } = [];
    public ICollection<CoverFieldValue> CoverFields { get; set; } = [];
    public ICollection<CoverFieldCorrection> CoverCorrections { get; set; } = [];
    public ICollection<CoverExtraction> CoverExtractions { get; set; } = [];
    public ICollection<BookletVerificationRecord> Verifications { get; set; } = [];
    public ICollection<PageAnomaly> Anomalies { get; set; } = [];
    public ICollection<BookletException> Exceptions { get; set; } = [];
    public ICollection<BookletApprovalRecord> Approvals { get; set; } = [];

    public bool IsFinal => Status is AnswerBookStatus.Approved or AnswerBookStatus.ReadyForEvaluation or AnswerBookStatus.Rejected;
    public bool IsBusy => Status is AnswerBookStatus.Uploaded or AnswerBookStatus.Processing;
    /// <summary>Started from its first page alone, and no answer page has been added yet.</summary>
    public bool AwaitsAnswerPages => Files.Any(f => f.Kind == ScannedFileKind.FirstPage && f.Status != ScannedFileStatus.Removed)
        && !Files.Any(f => f.Kind is ScannedFileKind.AnswerPages or ScannedFileKind.Book && f.Status != ScannedFileStatus.Removed);
}

/// <summary>A serial number PBTE issued for an examination. Barcodes outside the inventory are never accepted.</summary>
public class BarcodeInventoryItem : AuditableEntity
{
    public int ExaminationId { get; set; }
    public Examination Examination { get; set; } = null!;
    public required string Serial { get; set; }
    public string? Centre { get; set; }
    public BarcodeInventoryStatus Status { get; set; }
    public string? VoidReason { get; set; }
}

/// <summary>Append-only: every barcode read from or typed for a book, and what the inventory said about it.</summary>
public class AnswerBookBarcode
{
    public int Id { get; set; }
    public int AnswerBookId { get; set; }
    public string? Serial { get; set; }
    public BarcodeSource Source { get; set; }
    public decimal? Confidence { get; set; }
    public string? Format { get; set; }
    public int? PageSequence { get; set; }
    /// <summary>The cropped barcode image, stored encrypted.</summary>
    public string? ImageKey { get; set; }
    public string? Evidence { get; set; }
    public BarcodeValidation Validation { get; set; }
    /// <summary>The reason a person gave for typing it.</summary>
    public string? Reason { get; set; }
    public int? UserId { get; set; }
    public DateTime RecordedAt { get; set; }
}

/// <summary>One reading of the cover by the OCR engine.</summary>
public class CoverExtraction
{
    public int Id { get; set; }
    public int AnswerBookId { get; set; }
    public required string Engine { get; set; }
    public int? CoverPageSequence { get; set; }
    public decimal? MeanConfidence { get; set; }
    public DateTime ExtractedAt { get; set; }
}

/// <summary>The current value of one cover field beside what was read. Changes are kept in <see cref="CoverFieldCorrection"/>.</summary>
public class CoverFieldValue
{
    /// <summary>Anything read with less certainty must be confirmed by a person.</summary>
    public const decimal ReliableConfidence = 0.85m;

    public int Id { get; set; }
    public int AnswerBookId { get; set; }
    public CoverField Field { get; set; }
    public string? Value { get; set; }
    public string? ExtractedValue { get; set; }
    public decimal? Confidence { get; set; }
    public string? Evidence { get; set; }
    public string? ImageKey { get; set; }
    public bool IsConfirmed { get; set; }
    public int? ConfirmedBy { get; set; }
    public DateTime? ConfirmedAt { get; set; }

    public bool NeedsReview => !IsConfirmed && (Value is null || Confidence is null or < ReliableConfidence);
}

/// <summary>Append-only: every value a cover field has had, who set it, and why.</summary>
public class CoverFieldCorrection
{
    public int Id { get; set; }
    public int AnswerBookId { get; set; }
    public CoverField Field { get; set; }
    public CoverFieldChangeType Type { get; set; }
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    /// <summary>The confidence of the value read, when the change replaced or confirmed it.</summary>
    public decimal? OriginalConfidence { get; set; }
    public string? Reason { get; set; }
    /// <summary>Null when the system read the value.</summary>
    public int? UserId { get; set; }
    public DateTime OccurredAt { get; set; }
}

/// <summary>One run of the PBTE record checks. The newest is current; older ones stay as history.</summary>
public class BookletVerificationRecord
{
    public int Id { get; set; }
    public int AnswerBookId { get; set; }
    public CheckResult BarcodeIntegrity { get; set; }
    public CheckResult CandidateMatch { get; set; }
    public CheckResult ExaminationMatch { get; set; }
    public CheckResult SubjectMatch { get; set; }
    public CheckResult PaperMatch { get; set; }
    public CheckResult CoverDataQuality { get; set; }
    public CheckResult Outcome { get; set; }
    /// <summary>Each comparison made, as JSON: check, item, expected, found, result and explanation.</summary>
    public required string Findings { get; set; }
    /// <summary>Null when run by the system after processing or a correction.</summary>
    public int? RequestedBy { get; set; }
    public DateTime VerifiedAt { get; set; }
}

/// <summary>One scanned page in scan order. The original file is never altered; images are rendered from it.</summary>
public class AnswerBookPage
{
    public int Id { get; set; }
    public int AnswerBookId { get; set; }
    public int ScannedFileId { get; set; }
    public ScannedFile ScannedFile { get; set; } = null!;
    /// <summary>The page within its file, from 1.</summary>
    public int FilePage { get; set; }
    /// <summary>Position in the book as scanned, from 1.</summary>
    public int ScanSequence { get; set; }
    /// <summary>A page number printed or written on the page, only when a person records one.</summary>
    public int? DocumentPageNumber { get; set; }
    public bool IsCover { get; set; }
    /// <summary>The barcode printed on this inside page, as decoded. It names the physical booklet, never the candidate.</summary>
    public string? BarcodeValue { get; set; }
    public PageBarcodeStatus BarcodeStatus { get; set; }
    /// <summary>The page number carried by the page barcode, when PBTE prints one after the serial number.</summary>
    public int? BarcodePageNumber { get; set; }
    public PageClassification Classification { get; set; }
    public PageContent DetectedContent { get; set; }
    public decimal Confidence { get; set; }
    public decimal InkCoverage { get; set; }
    public decimal Sharpness { get; set; }
    public decimal Contrast { get; set; }
    public Readability Readability { get; set; }
    public int RotationDegrees { get; set; }
    public bool IsDamaged { get; set; }
    public int? DuplicateOfPageId { get; set; }
    public required string Fingerprint { get; set; }
    public string? ThumbnailKey { get; set; }
    public string? Note { get; set; }
    /// <summary>A person has looked at the page and settled its classification.</summary>
    public bool IsReviewed { get; set; }
    public int? ReviewedBy { get; set; }
    public DateTime? ReviewedAt { get; set; }

    /// <summary>Written and Blank are final; anything else is accounted for once a person has settled it.</summary>
    public bool IsAccountedFor => IsReviewed || Classification is PageClassification.Written or PageClassification.Blank;
}

/// <summary>Append-only: every classification a page has had.</summary>
public class PageClassificationChange
{
    public int Id { get; set; }
    public int PageId { get; set; }
    public int AnswerBookId { get; set; }
    public PageClassification? OldClassification { get; set; }
    public PageClassification NewClassification { get; set; }
    public ClassificationSource Source { get; set; }
    public decimal? Confidence { get; set; }
    public string? Reason { get; set; }
    public int? UserId { get; set; }
    public DateTime OccurredAt { get; set; }
}

/// <summary>Something unusual found on a page or in the page inventory.</summary>
public class PageAnomaly
{
    public int Id { get; set; }
    public int AnswerBookId { get; set; }
    public int? PageId { get; set; }
    public AnomalyType Type { get; set; }
    public AnomalyStatus Status { get; set; }
    public required string Description { get; set; }
    public DateTime DetectedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public int? ResolvedBy { get; set; }
    public string? Resolution { get; set; }
}

/// <summary>
/// A problem that stops a book from moving on until a person settles it. Critical ones hold the book; settling them
/// needs higher authority, and every resolution records who, when and why.
/// </summary>
public class BookletException
{
    public int Id { get; set; }
    public int AnswerBookId { get; set; }
    public AnswerBook AnswerBook { get; set; } = null!;
    public ExceptionType Type { get; set; }
    public ExceptionSeverity Severity { get; set; }
    public ExceptionStatus Status { get; set; }
    public CoverField? Field { get; set; }
    public int? PageId { get; set; }
    public int? AnomalyId { get; set; }
    public required string Description { get; set; }
    public string? Expected { get; set; }
    public string? Found { get; set; }
    public DateTime RaisedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
    /// <summary>Null when the problem went away after a correction was checked again.</summary>
    public int? ResolvedBy { get; set; }
    public ExceptionResolution? Resolution { get; set; }
    public string? ResolutionNote { get; set; }
}

/// <summary>A decision on a verified book by someone who did not work on it.</summary>
public class BookletApprovalRecord
{
    public int Id { get; set; }
    public int AnswerBookId { get; set; }
    public ApprovalDecision Decision { get; set; }
    public string? Comment { get; set; }
    /// <summary>The checks as they stood at the decision, as JSON.</summary>
    public required string Checklist { get; set; }
    public int DecidedBy { get; set; }
    public DateTime DecidedAt { get; set; }
}

/// <summary>Background reading of an answer book: barcode, cover and pages.</summary>
public class ProcessingJob
{
    public int Id { get; set; }
    public int AnswerBookId { get; set; }
    public AnswerBook AnswerBook { get; set; } = null!;
    public JobStatus Status { get; set; }
    public int Attempts { get; set; }
    public string? Engine { get; set; }
    public string? Error { get; set; }
    public DateTime RequestedAt { get; set; }
    public int? RequestedBy { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}
