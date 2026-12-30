using GradeX.Application.Common;
using GradeX.Domain.Academics;
using GradeX.Domain.Auditing;
using GradeX.Domain.Evaluation;
using GradeX.Domain.Common;
using GradeX.Domain.Identity;
using GradeX.Domain.Results;
using GradeX.Domain.Scanning;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace GradeX.Infrastructure.Persistence;

public sealed class GradeXDbContext(DbContextOptions<GradeXDbContext> options, ICurrentUser currentUser, TimeProvider clock)
    : DbContext(options), IApplicationDbContext
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<UserPermission> UserPermissions => Set<UserPermission>();
    public DbSet<Domain.FrontPages.FrontPageScan> FrontPageScans => Set<Domain.FrontPages.FrontPageScan>();
    public DbSet<Domain.FrontPages.FrontPageFieldValue> FrontPageFieldValues => Set<Domain.FrontPages.FrontPageFieldValue>();
    public DbSet<Domain.Checking.CheckingQuestionPaper> CheckingQuestionPapers => Set<Domain.Checking.CheckingQuestionPaper>();
    public DbSet<Domain.Checking.CheckingQuestion> CheckingQuestions => Set<Domain.Checking.CheckingQuestion>();
    public DbSet<Domain.Checking.StudentAnswerSubmission> StudentAnswerSubmissions => Set<Domain.Checking.StudentAnswerSubmission>();
    public DbSet<Domain.Checking.SubmissionPage> SubmissionPages => Set<Domain.Checking.SubmissionPage>();
    public DbSet<Domain.Checking.SubmissionAiMark> SubmissionAiMarks => Set<Domain.Checking.SubmissionAiMark>();
    public DbSet<Domain.Checking.SubmissionCheckedMark> SubmissionCheckedMarks => Set<Domain.Checking.SubmissionCheckedMark>();
    public DbSet<Domain.Checking.SubmissionDecision> SubmissionDecisions => Set<Domain.Checking.SubmissionDecision>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<UserSession> UserSessions => Set<UserSession>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    public DbSet<MfaRecoveryCode> MfaRecoveryCodes => Set<MfaRecoveryCode>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<AcademicSession> AcademicSessions => Set<AcademicSession>();
    public DbSet<Technology> Technologies => Set<Technology>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<Examination> Examinations => Set<Examination>();
    public DbSet<ExaminationSubject> ExaminationSubjects => Set<ExaminationSubject>();
    public DbSet<Candidate> Candidates => Set<Candidate>();
    public DbSet<OfficialRollNumber> OfficialRollNumbers => Set<OfficialRollNumber>();
    public DbSet<ExamRegistration> ExamRegistrations => Set<ExamRegistration>();
    public DbSet<RegistrationSubject> RegistrationSubjects => Set<RegistrationSubject>();
    public DbSet<PaperUpload> PaperUploads => Set<PaperUpload>();
    public DbSet<PaperUploadField> PaperUploadFields => Set<PaperUploadField>();
    public DbSet<PaperFieldChange> PaperFieldChanges => Set<PaperFieldChange>();
    public DbSet<PaperExtraction> PaperExtractions => Set<PaperExtraction>();
    public DbSet<Paper> Papers => Set<Paper>();
    public DbSet<PaperVersion> PaperVersions => Set<PaperVersion>();
    public DbSet<PaperPart> PaperParts => Set<PaperPart>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<AnswerKey> AnswerKeys => Set<AnswerKey>();
    public DbSet<AnswerKeyFile> AnswerKeyFiles => Set<AnswerKeyFile>();
    public DbSet<AnswerKeySuggestion> AnswerKeySuggestions => Set<AnswerKeySuggestion>();
    public DbSet<MarkingRubric> MarkingRubrics => Set<MarkingRubric>();
    public DbSet<DocumentEvent> DocumentEvents => Set<DocumentEvent>();
    public DbSet<ExaminerAssignment> ExaminerAssignments => Set<ExaminerAssignment>();
    public DbSet<AnswerBookAllocation> AnswerBookAllocations => Set<AnswerBookAllocation>();
    public DbSet<ScanningBatch> ScanningBatches => Set<ScanningBatch>();
    public DbSet<ScannedFile> ScannedFiles => Set<ScannedFile>();
    public DbSet<AnswerBook> AnswerBooks => Set<AnswerBook>();
    public DbSet<BarcodeInventoryItem> BarcodeInventory => Set<BarcodeInventoryItem>();
    public DbSet<AnswerBookBarcode> AnswerBookBarcodes => Set<AnswerBookBarcode>();
    public DbSet<CoverExtraction> CoverExtractions => Set<CoverExtraction>();
    public DbSet<CoverFieldValue> CoverFields => Set<CoverFieldValue>();
    public DbSet<CoverFieldCorrection> CoverFieldCorrections => Set<CoverFieldCorrection>();
    public DbSet<BookletVerificationRecord> BookletVerificationRecords => Set<BookletVerificationRecord>();
    public DbSet<AnswerBookPage> AnswerBookPages => Set<AnswerBookPage>();
    public DbSet<PageClassificationChange> PageClassifications => Set<PageClassificationChange>();
    public DbSet<PageAnomaly> PageAnomalies => Set<PageAnomaly>();
    public DbSet<BookletException> BookletExceptions => Set<BookletException>();
    public DbSet<BookletApprovalRecord> BookletApprovalRecords => Set<BookletApprovalRecord>();
    public DbSet<ProcessingJob> ProcessingJobs => Set<ProcessingJob>();
    public DbSet<EvaluationRun> EvaluationRuns => Set<EvaluationRun>();
    public DbSet<MarkRecommendation> MarkRecommendations => Set<MarkRecommendation>();
    public DbSet<MarkSheet> MarkSheets => Set<MarkSheet>();
    public DbSet<ResultBatch> ResultBatches => Set<ResultBatch>();
    public DbSet<CandidateResult> CandidateResults => Set<CandidateResult>();
    public DbSet<CandidateSubjectResult> CandidateSubjectResults => Set<CandidateSubjectResult>();
    public DbSet<ResultValidationRun> ResultValidationRuns => Set<ResultValidationRun>();
    public DbSet<ResultValidationException> ResultValidationExceptions => Set<ResultValidationException>();
    public DbSet<AnswerReading> AnswerReadings => Set<AnswerReading>();
    public DbSet<ReadAnswer> ReadAnswers => Set<ReadAnswer>();
    public DbSet<ReadAnswerChange> ReadAnswerChanges => Set<ReadAnswerChange>();
    public DbSet<EvaluationSettings> EvaluationSettings => Set<EvaluationSettings>();

    public void ClearChanges() => ChangeTracker.Clear();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(GradeXDbContext).Assembly);

        foreach (var entity in modelBuilder.Model.GetEntityTypes().Where(e => typeof(AuditableEntity).IsAssignableFrom(e.ClrType)))
        {
            modelBuilder.Entity(entity.ClrType).Property(nameof(AuditableEntity.RowVersion)).IsRowVersion();
            modelBuilder.Entity(entity.ClrType).HasIndex(nameof(AuditableEntity.IsActive));
        }
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configuration)
    {
        configuration.Properties<DateTime>().HaveConversion<UtcConverter>().HavePrecision(3);
        configuration.Properties<decimal>().HavePrecision(6, 2); // marks
        configuration.Properties<Enum>().HaveConversion<string>().HaveMaxLength(20);
    }

    public override async Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        foreach (var entry in ChangeTracker.Entries<AuditableEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = now;
                entry.Entity.CreatedBy = currentUser.UserId;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
                entry.Entity.UpdatedBy = currentUser.UserId;
            }
        }

        try
        {
            return await base.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("This record was changed by someone else. Reload and try again.");
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw new ConflictException("A record with the same unique value already exists.");
        }
    }

    public async Task InTransactionAsync(Func<Task> work, CancellationToken ct = default)
    {
        await using var transaction = await Database.BeginTransactionAsync(ct);
        await work();
        await transaction.CommitAsync(ct);
    }

    /// <summary>SQL Server datetime2 has no time zone; everything stored is UTC, so say so on the way out.</summary>
    private sealed class UtcConverter() : ValueConverter<DateTime, DateTime>(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
}
