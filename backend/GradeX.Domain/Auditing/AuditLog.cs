namespace GradeX.Domain.Auditing;

/// <summary>Append-only. A database trigger rejects updates and deletes.</summary>
public class AuditLog
{
    public long Id { get; set; }
    public DateTime OccurredAt { get; set; }
    public required string Action { get; set; }
    public bool Succeeded { get; set; }

    /// <summary>Who did it. Null for anonymous attempts and system actions.</summary>
    public int? ActorUserId { get; set; }
    /// <summary>Username at the time, or the attempted username for failed logins.</summary>
    public string? ActorName { get; set; }

    /// <summary>The user account affected, when there is one.</summary>
    public int? TargetUserId { get; set; }
    public string? EntityType { get; set; }
    public string? EntityId { get; set; }
    public required string Description { get; set; }
    /// <summary>JSON with before/after values. Never contains passwords, codes or secrets.</summary>
    public string? Details { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
}

public static class AuditActions
{
    public const string Login = "Auth.Login";
    public const string LoginFailed = "Auth.LoginFailed";
    public const string AccountLocked = "Auth.AccountLocked";
    public const string Logout = "Auth.Logout";
    public const string SessionRevoked = "Auth.SessionRevoked";
    public const string MfaFailed = "Auth.MfaFailed";
    public const string MfaEnrolled = "Auth.MfaEnrolled";
    public const string RecoveryCodeUsed = "Auth.RecoveryCodeUsed";
    public const string RecoveryCodesRegenerated = "Auth.RecoveryCodesRegenerated";
    public const string PasswordChanged = "Auth.PasswordChanged";
    public const string PasswordResetRequested = "Auth.PasswordResetRequested";
    public const string PasswordResetCompleted = "Auth.PasswordResetCompleted";
    public const string UserCreated = "User.Created";
    public const string UserUpdated = "User.Updated";
    public const string UserActivated = "User.Activated";
    public const string UserDeactivated = "User.Deactivated";
    public const string UserUnlocked = "User.Unlocked";
    public const string UserRolesChanged = "User.RolesChanged";
    public const string UserDutiesChanged = "User.DutiesChanged";
    public const string UserPasswordReset = "User.PasswordReset";
    public const string UserMfaReset = "User.MfaReset";
    public const string RoleCreated = "Role.Created";
    public const string RoleUpdated = "Role.Updated";
    public const string RolePermissionsChanged = "Role.PermissionsChanged";
    public const string AcademicSessionCreated = "AcademicSession.Created";
    public const string AcademicSessionUpdated = "AcademicSession.Updated";
    public const string TechnologyCreated = "Technology.Created";
    public const string TechnologyUpdated = "Technology.Updated";
    public const string SubjectCreated = "Subject.Created";
    public const string SubjectUpdated = "Subject.Updated";
    public const string ExaminationCreated = "Examination.Created";
    public const string ExaminationUpdated = "Examination.Updated";
    public const string ExaminationSubjectsChanged = "Examination.SubjectsChanged";
    public const string ExaminationStatusChanged = "Examination.StatusChanged";
    public const string ExaminationRegistrationOpened = "Examination.RegistrationOpened";
    public const string ExaminationRegistrationClosed = "Examination.RegistrationClosed";
    public const string CandidateCreated = "Candidate.Created";
    public const string CandidateUpdated = "Candidate.Updated";
    public const string RegistrationListImported = "Registration.ListImported";
    public const string RegistrationListEntryRemoved = "Registration.ListEntryRemoved";
    public const string RegistrationCreated = "Registration.Created";
    public const string RegistrationBulkCreated = "Registration.BulkCreated";
    public const string RegistrationSubjectsChanged = "Registration.SubjectsChanged";
    public const string RegistrationCancelled = "Registration.Cancelled";
    public const string PaperUploaded = "PaperUpload.Uploaded";
    public const string PaperExtracted = "PaperUpload.Extracted";
    public const string PaperExtractionFailed = "PaperUpload.ExtractionFailed";
    public const string PaperFieldsSaved = "PaperUpload.FieldsSaved";
    public const string PaperUploadVerified = "PaperUpload.Verified";
    public const string PaperUploadDiscarded = "PaperUpload.Discarded";
    public const string PaperOriginalOpened = "PaperUpload.OriginalOpened";
    public const string PaperQuestionsExtracted = "Paper.QuestionsExtracted";
    public const string PaperStructureConfirmed = "Paper.StructureConfirmed";
    public const string PaperCreated = "Paper.Created";
    public const string PaperUpdated = "Paper.Updated";
    public const string PaperScheduled = "Paper.Scheduled";
    public const string PaperVersionCreated = "Paper.VersionCreated";
    public const string PaperVersionUpdated = "Paper.VersionUpdated";
    public const string PaperStructureChanged = "Paper.StructureChanged";
    public const string PaperApproved = "Paper.Approved";
    public const string AnswerKeyCreated = "AnswerKey.Created";
    public const string AnswerKeyUpdated = "AnswerKey.Updated";
    public const string AnswerKeyApproved = "AnswerKey.Approved";
    public const string RubricCreated = "Rubric.Created";
    public const string RubricUpdated = "Rubric.Updated";
    public const string RubricApproved = "Rubric.Approved";
    /// <summary>The area is "Paper", "AnswerKey" or "Rubric".</summary>
    public static string Submitted(string area) => area + ".Submitted";
    public static string Withdrawn(string area) => area + ".Withdrawn";
    public static string Rejected(string area) => area + ".Rejected";
    public const string AssignmentCreated = "Assignment.Created";
    public const string AssignmentUpdated = "Assignment.Updated";
    public const string AssignmentStatusChanged = "Assignment.StatusChanged";
    public const string AssignmentBooksAllocated = "Assignment.BooksAllocated";
    public const string AssignmentBooksReleased = "Assignment.BooksReleased";
    public const string BatchCreated = "ScanBatch.Created";
    public const string BatchUpdated = "ScanBatch.Updated";
    public const string BatchOpened = "ScanBatch.Opened";
    public const string BatchClosed = "ScanBatch.Closed";
    public const string BarcodeInventoryImported = "BarcodeInventory.Imported";
    public const string BarcodeVoided = "BarcodeInventory.Voided";
    public const string AnswerBookUploaded = "AnswerBook.Uploaded";
    public const string AnswerBookProcessed = "AnswerBook.Processed";
    public const string AnswerBookProcessingFailed = "AnswerBook.ProcessingFailed";
    public const string AnswerBookReprocessed = "AnswerBook.Reprocessed";
    public const string AnswerBookBarcodeEntered = "AnswerBook.BarcodeEntered";
    public const string AnswerBookCoverCorrected = "AnswerBook.CoverCorrected";
    public const string AnswerBookVerified = "AnswerBook.Verified";
    public const string AnswerBookPageClassified = "AnswerBook.PageClassified";
    public const string AnswerBookInventoryRecorded = "AnswerBook.InventoryRecorded";
    public const string AnswerBookExceptionResolved = "AnswerBook.ExceptionResolved";
    public const string AnswerBookApproved = "AnswerBook.Approved";
    public const string AnswerBookRejected = "AnswerBook.Rejected";
    public const string AnswerBookReturned = "AnswerBook.Returned";
    public const string AnswerBookHandedOver = "AnswerBook.HandedOver";
    public const string AnswerBookOriginalOpened = "AnswerBook.OriginalOpened";
    public const string AnswerPagesAdded = "AnswerBook.PagesAdded";
    public const string AnswerPagePlaced = "AnswerBook.PagePlaced";
    public const string AnswerPilesUploaded = "ScanBatch.PileUploaded";
    public const string AnswerPilesSorted = "ScanBatch.PileSorted";
    public const string AnswerPageSetAside = "ScanBatch.PageSetAside";
    public const string AnswerKeyFileUploaded = "AnswerKey.FileUploaded";
    public const string AnswerKeyFileRead = "AnswerKey.FileRead";
    public const string AnswerKeyFileReadFailed = "AnswerKey.FileReadFailed";
    public const string AnswerKeyFileUsed = "AnswerKey.FileAnswersUsed";
    public const string AnswerKeyFileOpened = "AnswerKey.FileOpened";
    public const string EvaluationRequested = "Evaluation.Requested";
    public const string EvaluationCompleted = "Evaluation.Completed";
    public const string EvaluationFailed = "Evaluation.Failed";
    public const string ReadingCompleted = "Evaluation.ReadingCompleted";
    public const string AnswerReviewed = "Evaluation.AnswerReviewed";
    public const string SentForMarking = "Evaluation.SentForMarking";
    public const string EvaluationSettingsChanged = "Evaluation.SettingsChanged";
    public const string MarkRecorded = "Marking.MarkRecorded";
    public const string MarkingRestarted = "Marking.Restarted";
    public const string MarksSubmitted = "Marking.Submitted";
    public const string MarksRejected = "Marking.Rejected";
    public const string EvaluationChecksAccepted = "Evaluation.ChecksAccepted";
    public const string ResultsCompiled = "Results.Compiled";
    public const string ResultsRecompiled = "Results.Recompiled";
    public const string ResultsValidated = "Results.Validated";
    public const string ResultsDiscarded = "Results.Discarded";
    public const string ResultsExported = "Results.Exported";
    public const string UserPermissionsChanged = "User.PermissionsChanged";
    public const string UserDeleted = "User.Deleted";
    public const string FrontPageUploaded = "FrontPage.Uploaded";
    public const string FrontPageSaved = "FrontPage.Saved";
    public const string FrontPageCancelled = "FrontPage.Cancelled";
    public const string CheckingStarted = "Checking.Started";
    public const string CheckingPaperUploaded = "Checking.PaperUploaded";
    public const string CheckingPaperRead = "Checking.PaperRead";
    public const string CheckingPaperReady = "Checking.PaperReady";
    public const string CheckingPagesAdded = "Checking.PagesAdded";
    public const string CheckingPagesChanged = "Checking.PagesChanged";
    public const string CheckingSent = "Checking.SentToAi";
    public const string CheckingEvaluated = "Checking.Evaluated";
    public const string CheckingEvaluationFailed = "Checking.EvaluationFailed";
    public const string CheckingMarksChecked = "Checking.MarksChecked";
    public const string CheckingSubmitted = "Checking.Submitted";
    public const string CheckingApproved = "Checking.Approved";
    public const string CheckingSentBack = "Checking.SentBack";
    public const string CheckingCancelled = "Checking.Cancelled";

    public static readonly IReadOnlyList<string> All =
    [
        Login, LoginFailed, AccountLocked, Logout, SessionRevoked, MfaFailed, MfaEnrolled, RecoveryCodeUsed,
        RecoveryCodesRegenerated, PasswordChanged, PasswordResetRequested, PasswordResetCompleted,
        UserCreated, UserUpdated, UserActivated, UserDeactivated, UserUnlocked, UserRolesChanged, UserDutiesChanged,
        UserPasswordReset, UserMfaReset, RoleCreated, RoleUpdated, RolePermissionsChanged,
        AcademicSessionCreated, AcademicSessionUpdated, TechnologyCreated, TechnologyUpdated,
        SubjectCreated, SubjectUpdated, ExaminationCreated, ExaminationUpdated,
        ExaminationSubjectsChanged, ExaminationStatusChanged, ExaminationRegistrationOpened, ExaminationRegistrationClosed,
        CandidateCreated, CandidateUpdated, RegistrationListImported, RegistrationListEntryRemoved,
        RegistrationCreated, RegistrationBulkCreated, RegistrationSubjectsChanged, RegistrationCancelled,
        PaperUploaded, PaperExtracted, PaperExtractionFailed, PaperFieldsSaved, PaperUploadVerified, PaperUploadDiscarded,
        PaperOriginalOpened, PaperQuestionsExtracted, PaperStructureConfirmed, PaperCreated, PaperUpdated, PaperScheduled, PaperVersionCreated,
        PaperVersionUpdated, PaperStructureChanged, PaperApproved, AnswerKeyCreated,
        AnswerKeyUpdated, AnswerKeyApproved, RubricCreated, RubricUpdated,
        RubricApproved, AssignmentCreated, AssignmentUpdated, AssignmentStatusChanged,
        AssignmentBooksAllocated, AssignmentBooksReleased,
        BatchCreated, BatchUpdated, BatchOpened, BatchClosed, BarcodeInventoryImported, BarcodeVoided,
        AnswerBookUploaded, AnswerBookProcessed, AnswerBookProcessingFailed, AnswerBookReprocessed, AnswerBookBarcodeEntered,
        AnswerBookCoverCorrected, AnswerBookVerified, AnswerBookPageClassified, AnswerBookInventoryRecorded, AnswerBookExceptionResolved,
        AnswerBookApproved, AnswerBookRejected, AnswerBookReturned, AnswerBookHandedOver, AnswerBookOriginalOpened,
        AnswerPagesAdded, AnswerPagePlaced, AnswerPilesUploaded, AnswerPilesSorted, AnswerPageSetAside,
        AnswerKeyFileUploaded, AnswerKeyFileRead, AnswerKeyFileReadFailed, AnswerKeyFileUsed, AnswerKeyFileOpened,
        EvaluationRequested, EvaluationCompleted, EvaluationFailed, ReadingCompleted, AnswerReviewed, SentForMarking, EvaluationSettingsChanged, MarkRecorded, MarkingRestarted, MarksSubmitted, MarksRejected, EvaluationChecksAccepted,
        ResultsCompiled, ResultsRecompiled, ResultsValidated, ResultsDiscarded, ResultsExported,
        UserPermissionsChanged, UserDeleted, FrontPageUploaded, FrontPageSaved, FrontPageCancelled,
        CheckingStarted, CheckingPaperUploaded, CheckingPaperRead, CheckingPaperReady, CheckingPagesAdded, CheckingPagesChanged, CheckingSent,
        CheckingEvaluated, CheckingEvaluationFailed, CheckingMarksChecked, CheckingSubmitted, CheckingApproved, CheckingSentBack, CheckingCancelled,
        .. new[] { "Paper", "AnswerKey", "Rubric" }.SelectMany(area => new[] { Submitted(area), Withdrawn(area), Rejected(area) })
    ];
}
