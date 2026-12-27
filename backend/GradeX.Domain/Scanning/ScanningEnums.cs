namespace GradeX.Domain.Scanning;

/// <summary>Whether a page carries handwriting, as far as the analysis can tell.</summary>
public enum PageContent { Written, Blank, Uncertain }

public enum Readability { Good, Poor, Unreadable }

/// <summary>The fields of the PBTE answer-book cover, in the order they are printed.</summary>
public enum CoverField
{
    BarcodeSerial, RollNumber, RollNumberInWords, ExaminationName, ExamDate, SubjectName, SubjectCode, Technology, PaperType,
    CandidateSignature, SuperintendentSignature, MarksTable
}

public enum BatchStatus { Draft, Open, Closed }

/// <summary>Sorting, Sorted: a pile waiting to be, or already, split into books. Unmatched: a page of a pile no book could be found for.</summary>
public enum ScannedFileStatus { Received, Processing, Processed, Failed, Removed, Sorting, Sorted, Unmatched }

/// <summary>
/// Book: a whole answer book in one upload (first page and answer pages). FirstPage: step 1, the first page alone.
/// AnswerPages: step 2, pages added to one book or sorted out of a pile. Pile: step 2, answer pages of many books together.
/// </summary>
public enum ScannedFileKind { Book, FirstPage, AnswerPages, Pile }

/// <summary>
/// Where an answer book stands. The pending stages follow each other; Exception holds the book because of a critical
/// problem; ManualReview waits for a person to settle a warning; Verified waits for a second person to approve.
/// </summary>
public enum AnswerBookStatus
{
    Uploaded, Processing, BarcodeVerificationPending, BarcodeVerified, CoverVerificationPending, CandidateVerificationPending,
    PageVerificationPending, Exception, ManualReview, Verified, Approved, ReadyForEvaluation, Rejected, AwaitingAnswerPages
}

public enum BarcodeSource { Scanned, Manual }

/// <summary>What the inventory says about a serial number.</summary>
public enum BarcodeValidation { Valid, Unreadable, NotInInventory, OtherExamination, Voided, AlreadyUsed, DuplicateInBatch }

public enum BarcodeInventoryStatus { Issued, Voided }

public enum CoverFieldChangeType { Extracted, Corrected, Confirmed }

public enum CheckResult { Passed, Failed, ManualReview }

/// <summary>What a page is, after analysis and review. Only Written and Blank are final; the rest need a person.</summary>
public enum PageClassification { Written, Blank, Unreadable, Damaged, Rotated, SuspectedDuplicate, Uncertain }

/// <summary>
/// What the barcode printed on an inside page says. NotChecked: the cover, or a booklet whose pages carry no barcodes.
/// </summary>
public enum PageBarcodeStatus { NotChecked, Matched, OtherBook, Unreadable }

public enum ClassificationSource { System, Person }

/// <summary>
/// How sure the system is that every sheet was received. Without page numbers or markers in the booklet it can never
/// name a missing page, so ConfirmedMissing is used only when a person records evidence.
/// </summary>
public enum InventoryStatus { Complete, SuspectedIncomplete, Uncertain, ConfirmedMissing }

public enum AnomalyType { SuspectedDuplicate, Damaged, Unreadable, PoorQuality, Rotated, UncertainContent, UncertainOrder, SuspectedIncomplete, ConfirmedMissing }

public enum AnomalyStatus { Open, Resolved }

public enum ExceptionSeverity { Warning, Critical }

public enum ExceptionStatus { Open, Resolved }

public enum ExceptionType
{
    ProcessingFailed, BarcodeUnreadable, BarcodeNotInInventory, BarcodeOtherExamination, BarcodeVoided, BarcodeAlreadyUsed, BarcodeDuplicateInBatch,
    RollNumberUnreadable, RollNumberNotFound, RegistrationCancelled, NotRegisteredForSubject, DuplicateCandidateBook,
    TechnologyMismatch, ExaminationMismatch, DateMismatch, SubjectMismatch, SubjectCodeMismatch, PaperMismatch,
    LowConfidence, MissingCoverField, MissingSignature, MarksAlreadyEntered,
    DuplicatePage, DamagedPage, UnreadablePage, RotatedPage, UncertainPage, PageOrder, IncompleteBooklet, ReturnedByApprover,
    PageFromOtherBook, PageBarcodeUnreadable
}

/// <summary>How an exception was closed.</summary>
public enum ExceptionResolution { Corrected, Accepted, Rejected }

public enum ApprovalDecision { Approved, Rejected, Returned }

public enum JobStatus { Queued, Running, Completed, Failed }
