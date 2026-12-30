using GradeX.Domain.Checking;
using GradeX.Domain.FrontPages;
using GradeX.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GradeX.Infrastructure.Persistence.Configurations;

internal sealed class CheckingQuestionPaperConfiguration : IEntityTypeConfiguration<CheckingQuestionPaper>
{
    public const string LockTrigger = "TR_CheckingQuestionPapers_Locked";

    public void Configure(EntityTypeBuilder<CheckingQuestionPaper> b)
    {
        b.ToTable("CheckingQuestionPapers", t =>
        {
            t.HasTrigger(LockTrigger);
            t.HasCheckConstraint("CK_CheckingQuestionPapers_Ready", "[Status] <> 'Ready' OR ([ReadyAt] IS NOT NULL AND [ReadyBy] IS NOT NULL)");
            t.HasCheckConstraint("CK_CheckingQuestionPapers_Replaced", "[Status] <> 'Replaced' OR ([ReplacedAt] IS NOT NULL AND [ReplacedBy] IS NOT NULL)");
            t.HasCheckConstraint("CK_CheckingQuestionPapers_Version", "[Version] >= 1");
        });
        b.Property(x => x.Number).HasMaxLength(20);
        b.HasIndex(x => x.Number).IsUnique().HasFilter("[Number] <> ''");
        b.Property(x => x.SubjectCode).HasMaxLength(30);
        b.Property(x => x.ExaminationName).HasMaxLength(150);
        b.Property(x => x.FileName).HasMaxLength(200);
        b.Property(x => x.ContentType).HasMaxLength(50);
        b.Property(x => x.Sha256).HasMaxLength(64).IsFixedLength().IsUnicode(false);
        b.Property(x => x.StorageKey).HasMaxLength(100);
        b.Property(x => x.Engine).HasMaxLength(100);
        b.Property(x => x.ReadError).HasMaxLength(500);
        b.Property(x => x.Instructions).HasMaxLength(1000);
        // One checking reference per subject and examination at a time.
        b.HasIndex(x => new { x.SubjectCode, x.ExaminationName }).IsUnique().HasFilter("[Status] = 'Ready'").HasDatabaseName("UX_CheckingQuestionPapers_Ready");
        b.HasIndex(x => new { x.SubjectCode, x.Status });

        b.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ReadyBy).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ReplacedBy).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Questions).WithOne().HasForeignKey(x => x.CheckingQuestionPaperId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class CheckingQuestionConfiguration : IEntityTypeConfiguration<CheckingQuestion>
{
    public const string LockTrigger = "TR_CheckingQuestions_Locked";

    public void Configure(EntityTypeBuilder<CheckingQuestion> b)
    {
        b.ToTable("CheckingQuestions", t =>
        {
            t.HasTrigger(LockTrigger);
            t.HasCheckConstraint("CK_CheckingQuestions_Marks", "[Marks] >= 0");
            t.HasCheckConstraint("CK_CheckingQuestions_Confidence", "[Confidence] >= 0 AND [Confidence] <= 1");
            t.HasCheckConstraint("CK_CheckingQuestions_Attempt", "[PartAttemptCount] IS NULL OR [PartAttemptCount] >= 1");
        });
        b.Property(x => x.Part).HasMaxLength(100);
        b.Property(x => x.Number).HasMaxLength(20);
        b.Property(x => x.Text).HasMaxLength(4000);
        b.Property(x => x.Marks).HasPrecision(6, 2);
        b.Property(x => x.ReviewReason).HasMaxLength(500);
        b.HasIndex(x => new { x.CheckingQuestionPaperId, x.Sequence }).IsUnique();
    }
}

internal sealed class StudentAnswerSubmissionConfiguration : IEntityTypeConfiguration<StudentAnswerSubmission>
{
    public const string LockTrigger = "TR_StudentAnswerSubmissions_Approved";

    public void Configure(EntityTypeBuilder<StudentAnswerSubmission> b)
    {
        b.ToTable("StudentAnswerSubmissions", t =>
        {
            t.HasTrigger(LockTrigger);
            t.HasCheckConstraint("CK_StudentAnswerSubmissions_Approved",
                "[Status] <> 'Approved' OR ([ApprovedAt] IS NOT NULL AND [ApprovedBy] IS NOT NULL AND [FinalMarks] IS NOT NULL AND [QuestionPaperId] IS NOT NULL)");
            // The approver is never the person who started it, sent it to the AI or sent the checked marks for approval.
            t.HasCheckConstraint("CK_StudentAnswerSubmissions_Approver",
                "[ApprovedBy] IS NULL OR ([ApprovedBy] <> [CreatedBy] AND [ApprovedBy] <> ISNULL([SentBy], 0) AND [ApprovedBy] <> ISNULL([SubmittedBy], 0))");
            t.HasCheckConstraint("CK_StudentAnswerSubmissions_Cancelled", "[Status] <> 'Cancelled' OR [CancelledAt] IS NOT NULL");
        });
        b.Property(x => x.Number).HasMaxLength(20);
        b.HasIndex(x => x.Number).IsUnique().HasFilter("[Number] <> ''");
        b.Property(x => x.Status).HasMaxLength(20);
        b.Property(x => x.RollNumber).HasMaxLength(20);
        b.Property(x => x.SubjectCode).HasMaxLength(30);
        b.Property(x => x.SubjectName).HasMaxLength(150);
        b.Property(x => x.ExaminationName).HasMaxLength(150);
        b.Property(x => x.PaperType).HasMaxLength(5);
        b.Property(x => x.AiEngine).HasMaxLength(100);
        b.Property(x => x.AiError).HasMaxLength(500);
        b.Property(x => x.FinalMarks).HasPrecision(7, 2);
        b.Property(x => x.MaximumMarks).HasPrecision(7, 2);
        b.Property(x => x.CancelReason).HasMaxLength(500);
        // One open answer book per saved front page.
        b.HasIndex(x => x.FrontPageScanId).IsUnique().HasFilter("[Status] <> 'Cancelled'").HasDatabaseName("UX_StudentAnswerSubmissions_FrontPage");
        b.HasIndex(x => new { x.RollNumber, x.SubjectCode });
        b.HasIndex(x => new { x.Status, x.CreatedAt });

        b.HasOne(x => x.FrontPage).WithMany().HasForeignKey(x => x.FrontPageScanId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.QuestionPaper).WithMany().HasForeignKey(x => x.QuestionPaperId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.SentBy).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.SubmittedBy).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ApprovedBy).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.CancelledBy).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Pages).WithOne().HasForeignKey(x => x.SubmissionId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.AiMarks).WithOne().HasForeignKey(x => x.SubmissionId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.CheckedMarks).WithOne().HasForeignKey(x => x.SubmissionId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Decisions).WithOne().HasForeignKey(x => x.SubmissionId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class SubmissionPageConfiguration : IEntityTypeConfiguration<SubmissionPage>
{
    public const string LockTrigger = "TR_SubmissionPages_Locked";

    public void Configure(EntityTypeBuilder<SubmissionPage> b)
    {
        b.ToTable("SubmissionPages", t =>
        {
            t.HasTrigger(LockTrigger);
            // Page 1 is the front page; reordering passes through negative numbers.
            t.HasCheckConstraint("CK_SubmissionPages_Number", "[PageNumber] >= 2 OR [PageNumber] < 0");
        });
        b.Property(x => x.FileName).HasMaxLength(200);
        b.Property(x => x.StorageKey).HasMaxLength(100);
        b.Property(x => x.ThumbnailKey).HasMaxLength(100);
        b.Property(x => x.Sha256).HasMaxLength(64).IsFixedLength().IsUnicode(false);
        b.HasIndex(x => new { x.SubmissionId, x.PageNumber }).IsUnique();
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UploadedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class SubmissionAiMarkConfiguration : IEntityTypeConfiguration<SubmissionAiMark>
{
    public const string LockTrigger = "TR_SubmissionAiMarks_Immutable";

    public void Configure(EntityTypeBuilder<SubmissionAiMark> b)
    {
        b.ToTable("SubmissionAiMarks", t =>
        {
            t.HasTrigger(LockTrigger);
            t.HasCheckConstraint("CK_SubmissionAiMarks_Marks", "[Marks] >= 0 AND [Marks] <= [MaximumMarks]");
        });
        b.Property(x => x.Marks).HasPrecision(6, 2);
        b.Property(x => x.MaximumMarks).HasPrecision(6, 2);
        b.Property(x => x.Pages).HasMaxLength(100);
        b.Property(x => x.Reasoning).HasMaxLength(2000);
        b.Property(x => x.Feedback).HasMaxLength(2000);
        b.Property(x => x.ReviewReason).HasMaxLength(1000);
        b.HasIndex(x => new { x.SubmissionId, x.Run, x.QuestionId }).IsUnique();
        b.HasOne<CheckingQuestion>().WithMany().HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class SubmissionCheckedMarkConfiguration : IEntityTypeConfiguration<SubmissionCheckedMark>
{
    public const string LockTrigger = "TR_SubmissionCheckedMarks_Locked";

    public void Configure(EntityTypeBuilder<SubmissionCheckedMark> b)
    {
        b.ToTable("SubmissionCheckedMarks", t =>
        {
            t.HasTrigger(LockTrigger);
            t.HasCheckConstraint("CK_SubmissionCheckedMarks_Marks", "[Marks] >= 0");
        });
        b.Property(x => x.Marks).HasPrecision(6, 2);
        b.Property(x => x.Reason).HasMaxLength(500);
        b.HasIndex(x => new { x.SubmissionId, x.QuestionId }).IsUnique();
        b.HasOne<CheckingQuestion>().WithMany().HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.CheckedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class SubmissionDecisionConfiguration : IEntityTypeConfiguration<SubmissionDecision>
{
    public const string LockTrigger = "TR_SubmissionDecisions_Immutable";

    public void Configure(EntityTypeBuilder<SubmissionDecision> b)
    {
        b.ToTable("SubmissionDecisions", t =>
        {
            t.HasTrigger(LockTrigger);
            t.HasCheckConstraint("CK_SubmissionDecisions_Reason", "[Decision] = 'Approved' OR [Reason] IS NOT NULL");
        });
        b.Property(x => x.Decision).HasMaxLength(30);
        b.Property(x => x.Reason).HasMaxLength(500);
        b.Property(x => x.Marks).HasPrecision(7, 2);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.DecidedBy).OnDelete(DeleteBehavior.Restrict);
    }
}
