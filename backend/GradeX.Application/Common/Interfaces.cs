using GradeX.Domain.Academics;
using GradeX.Domain.Auditing;
using GradeX.Domain.Evaluation;
using GradeX.Domain.Identity;
using GradeX.Domain.Results;
using GradeX.Domain.Scanning;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Common;

public interface IApplicationDbContext
{
    DbSet<User> Users { get; }
    DbSet<Role> Roles { get; }
    DbSet<Permission> Permissions { get; }
    DbSet<UserRole> UserRoles { get; }
    DbSet<UserPermission> UserPermissions { get; }
    DbSet<Domain.FrontPages.FrontPageScan> FrontPageScans { get; }
    DbSet<Domain.FrontPages.FrontPageFieldValue> FrontPageFieldValues { get; }
    DbSet<Domain.Checking.CheckingQuestionPaper> CheckingQuestionPapers { get; }
    DbSet<Domain.Checking.CheckingQuestion> CheckingQuestions { get; }
    DbSet<Domain.Checking.StudentAnswerSubmission> StudentAnswerSubmissions { get; }
    DbSet<Domain.Checking.SubmissionPage> SubmissionPages { get; }
    DbSet<Domain.Checking.SubmissionAiMark> SubmissionAiMarks { get; }
    DbSet<Domain.Checking.SubmissionCheckedMark> SubmissionCheckedMarks { get; }
    DbSet<Domain.Checking.SubmissionDecision> SubmissionDecisions { get; }
    DbSet<RolePermission> RolePermissions { get; }
    DbSet<UserSession> UserSessions { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<PasswordResetToken> PasswordResetTokens { get; }
    DbSet<MfaRecoveryCode> MfaRecoveryCodes { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<AcademicSession> AcademicSessions { get; }
    DbSet<Technology> Technologies { get; }
    DbSet<Subject> Subjects { get; }
    DbSet<Examination> Examinations { get; }
    DbSet<ExaminationSubject> ExaminationSubjects { get; }
    DbSet<Candidate> Candidates { get; }
    DbSet<OfficialRollNumber> OfficialRollNumbers { get; }
    DbSet<ExamRegistration> ExamRegistrations { get; }
    DbSet<RegistrationSubject> RegistrationSubjects { get; }
    DbSet<PaperUpload> PaperUploads { get; }
    DbSet<PaperUploadField> PaperUploadFields { get; }
    DbSet<PaperFieldChange> PaperFieldChanges { get; }
    DbSet<PaperExtraction> PaperExtractions { get; }
    DbSet<Paper> Papers { get; }
    DbSet<PaperVersion> PaperVersions { get; }
    DbSet<PaperPart> PaperParts { get; }
    DbSet<Question> Questions { get; }
    DbSet<AnswerKey> AnswerKeys { get; }
    DbSet<AnswerKeyFile> AnswerKeyFiles { get; }
    DbSet<AnswerKeySuggestion> AnswerKeySuggestions { get; }
    DbSet<MarkingRubric> MarkingRubrics { get; }
    DbSet<DocumentEvent> DocumentEvents { get; }
    DbSet<ExaminerAssignment> ExaminerAssignments { get; }
    DbSet<AnswerBookAllocation> AnswerBookAllocations { get; }
    DbSet<ScanningBatch> ScanningBatches { get; }
    DbSet<ScannedFile> ScannedFiles { get; }
    DbSet<AnswerBook> AnswerBooks { get; }
    DbSet<BarcodeInventoryItem> BarcodeInventory { get; }
    DbSet<AnswerBookBarcode> AnswerBookBarcodes { get; }
    DbSet<CoverExtraction> CoverExtractions { get; }
    DbSet<CoverFieldValue> CoverFields { get; }
    DbSet<CoverFieldCorrection> CoverFieldCorrections { get; }
    DbSet<BookletVerificationRecord> BookletVerificationRecords { get; }
    DbSet<AnswerBookPage> AnswerBookPages { get; }
    DbSet<PageClassificationChange> PageClassifications { get; }
    DbSet<PageAnomaly> PageAnomalies { get; }
    DbSet<BookletException> BookletExceptions { get; }
    DbSet<BookletApprovalRecord> BookletApprovalRecords { get; }
    DbSet<ProcessingJob> ProcessingJobs { get; }
    DbSet<AnswerReading> AnswerReadings { get; }
    DbSet<ReadAnswer> ReadAnswers { get; }
    DbSet<ReadAnswerChange> ReadAnswerChanges { get; }
    DbSet<EvaluationSettings> EvaluationSettings { get; }
    DbSet<EvaluationRun> EvaluationRuns { get; }
    DbSet<MarkRecommendation> MarkRecommendations { get; }
    DbSet<MarkSheet> MarkSheets { get; }
    DbSet<ResultBatch> ResultBatches { get; }
    DbSet<CandidateResult> CandidateResults { get; }
    DbSet<CandidateSubjectResult> CandidateSubjectResults { get; }
    DbSet<ResultValidationRun> ResultValidationRuns { get; }
    DbSet<ResultValidationException> ResultValidationExceptions { get; }
    Task<int> SaveChangesAsync(CancellationToken ct = default);
    /// <summary>Forgets every change not yet saved, after a failed unit of work.</summary>
    void ClearChanges();
    /// <summary>Runs several saves as one transaction.</summary>
    Task InTransactionAsync(Func<Task> work, CancellationToken ct = default);
}

/// <summary>The caller of the current request, re-read from the database on every request.</summary>
public interface ICurrentUser
{
    int? UserId { get; }
    string? Username { get; }
    Guid? SessionId { get; }
    IReadOnlySet<string> Permissions { get; }
    string? IpAddress { get; }
    string? UserAgent { get; }
}

public static class CurrentUserExtensions
{
    public static int RequireUserId(this ICurrentUser user) =>
        user.UserId ?? throw new AuthenticationFailedException("Please sign in.");
}

public interface IPasswordService
{
    string Hash(string password);
    /// <summary>Pass a null hash for unknown users so both paths take the same time.</summary>
    bool Verify(string? hash, string password);
    string GenerateTemporary();
}

public interface ITokenService
{
    (string Token, DateTime ExpiresAt) CreateAccessToken(User user, Guid sessionId);
    /// <summary>Short-lived proof that the password step succeeded. Useless as an access token.</summary>
    string CreateMfaToken(User user);
    Task<(int UserId, Guid SecurityStamp)?> ReadMfaTokenAsync(string token);
    /// <summary>256-bit random URL-safe token.</summary>
    string CreateOpaqueToken();
    string HashToken(string token);
}

public interface ITotpService
{
    string GenerateSecret();
    string BuildQrCodeDataUrl(string secret, string accountName);
    /// <summary>Returns the matched time step, or null if the code is wrong or not newer than <paramref name="lastUsedStep"/>.</summary>
    long? Verify(string secret, string code, long? lastUsedStep);
}

public interface ISecretProtector
{
    string Protect(string plaintext);
    string Unprotect(string protectedText);
}

public sealed record EmailMessage(string To, string Subject, string Body);

public interface IEmailQueue
{
    void Enqueue(EmailMessage message);
}
