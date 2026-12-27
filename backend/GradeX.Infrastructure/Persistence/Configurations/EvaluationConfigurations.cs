using GradeX.Domain.Academics;
using GradeX.Domain.Evaluation;
using GradeX.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GradeX.Infrastructure.Persistence.Configurations;

internal sealed class EvaluationRunConfiguration : IEntityTypeConfiguration<EvaluationRun>
{
    public void Configure(EntityTypeBuilder<EvaluationRun> b)
    {
        b.ToTable("EvaluationRuns", t => t.HasCheckConstraint("CK_EvaluationRuns_Completed",
            "[Status] <> 'Completed' OR ([CompletedAt] IS NOT NULL AND [AnswerKeyId] IS NOT NULL AND [RubricId] IS NOT NULL AND [Engine] IS NOT NULL)"));
        b.Property(x => x.Engine).HasMaxLength(100);
        b.Property(x => x.Error).HasMaxLength(500);
        b.Property(x => x.PagesSent).HasMaxLength(500);
        b.Property(x => x.PagesWithheld).HasMaxLength(500);
        b.Property(x => x.ChecksNote).HasMaxLength(1000);
        b.Property(x => x.CheckProblems).HasMaxLength(4000);
        b.ToTable(t => t.HasCheckConstraint("CK_EvaluationRuns_ChecksAccepted", "[ChecksAcceptedAt] IS NULL OR ([ChecksAcceptedBy] IS NOT NULL AND [ChecksNote] IS NOT NULL)"));
        b.HasOne<GradeX.Domain.Identity.User>().WithMany().HasForeignKey(x => x.ChecksAcceptedBy).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.Status, x.Id });
        b.HasIndex(x => new { x.AnswerBookId, x.Id });
        // A book is evaluated once at a time.
        b.HasIndex(x => x.AnswerBookId, "UX_EvaluationRuns_Active").IsUnique().HasFilter("[Status] IN ('Queued', 'Running')");
        b.HasOne(x => x.AnswerBook).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Reading).WithMany().HasForeignKey(x => x.ReadingId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<PaperVersion>().WithMany().HasForeignKey(x => x.PaperVersionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<AnswerKey>().WithMany().HasForeignKey(x => x.AnswerKeyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MarkingRubric>().WithMany().HasForeignKey(x => x.RubricId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.RequestedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class MarkRecommendationConfiguration : IEntityTypeConfiguration<MarkRecommendation>
{
    public void Configure(EntityTypeBuilder<MarkRecommendation> b)
    {
        b.ToTable("MarkRecommendations", t =>
        {
            t.HasTrigger("TR_MarkRecommendations_Immutable");
            t.HasCheckConstraint("CK_MarkRecommendations_Marks", "[RecommendedMarks] >= 0 AND [RecommendedMarks] <= [MaximumMarks]");
            t.HasCheckConstraint("CK_MarkRecommendations_Unanswered", "[IsAnswered] = 1 OR [RecommendedMarks] = 0");
        });
        b.Property(x => x.Pages).HasMaxLength(500);
        b.Property(x => x.ReadingConfidence).HasPrecision(4, 3);
        b.Property(x => x.MappingConfidence).HasPrecision(4, 3);
        b.Property(x => x.MarkingConfidence).HasPrecision(4, 3);
        b.Property(x => x.ReviewReason).HasMaxLength(1000);
        b.HasIndex(x => new { x.RunId, x.QuestionId }).IsUnique();
        b.HasOne<EvaluationRun>().WithMany(x => x.Recommendations).HasForeignKey(x => x.RunId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Question).WithMany().OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class MarkSheetConfiguration : IEntityTypeConfiguration<MarkSheet>
{
    public void Configure(EntityTypeBuilder<MarkSheet> b)
    {
        b.ToTable("MarkSheets", t =>
        {
            t.HasTrigger("TR_MarkSheets_Locked");
            t.HasCheckConstraint("CK_MarkSheets_Submitted",
                "[Status] <> 'Submitted' OR ([SubmittedAt] IS NOT NULL AND [TotalMarks] IS NOT NULL AND [TotalMarks] >= 0 AND [TotalMarks] <= [MaximumMarks])");
            t.HasCheckConstraint("CK_MarkSheets_Rejected", "[Status] <> 'Rejected' OR ([SubmittedAt] IS NOT NULL AND [Comment] IS NOT NULL)");
        });
        b.Property(x => x.Comment).HasMaxLength(1000);
        // A rejected check stays; the next check of the same book is a new sheet.
        b.HasIndex(x => x.AnswerBookId).IsUnique().HasFilter("[Status] <> 'Rejected'");
        b.HasIndex(x => new { x.ReviewerId, x.Status });
        b.HasOne(x => x.AnswerBook).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Reviewer).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Decider).WithMany().HasForeignKey(x => x.DecidedBy).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<PaperVersion>().WithMany().HasForeignKey(x => x.PaperVersionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MarkingRubric>().WithMany().HasForeignKey(x => x.RubricId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ExaminerMarkConfiguration : IEntityTypeConfiguration<ExaminerMark>
{
    public void Configure(EntityTypeBuilder<ExaminerMark> b)
    {
        b.ToTable("ExaminerMarks", t =>
        {
            // Marks of a submitted sheet cannot change, whatever the application does.
            t.HasTrigger("TR_ExaminerMarks_Locked");
            t.HasCheckConstraint("CK_ExaminerMarks_Marks", "[Marks] >= 0");
        });
        b.Property(x => x.Reason).HasMaxLength(1000);
        b.Property(x => x.Feedback).HasMaxLength(2000);
        b.HasIndex(x => new { x.MarkSheetId, x.QuestionId }).IsUnique();
        b.HasOne<MarkSheet>().WithMany(x => x.Marks).HasForeignKey(x => x.MarkSheetId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Question).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Recommendation).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.MarkedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AnswerReadingConfiguration : IEntityTypeConfiguration<AnswerReading>
{
    public void Configure(EntityTypeBuilder<AnswerReading> b)
    {
        b.ToTable("AnswerReadings", t => t.HasCheckConstraint("CK_AnswerReadings_Completed", "[Status] <> 'Completed' OR ([CompletedAt] IS NOT NULL AND [Engine] IS NOT NULL)"));
        b.Property(x => x.Engine).HasMaxLength(100);
        b.Property(x => x.Error).HasMaxLength(500);
        b.Property(x => x.PagesSent).HasMaxLength(500);
        b.Property(x => x.PagesWithheld).HasMaxLength(500);
        b.HasIndex(x => new { x.Status, x.Id });
        b.HasIndex(x => new { x.AnswerBookId, x.Id });
        // A book is read once at a time.
        b.HasIndex(x => x.AnswerBookId, "UX_AnswerReadings_Active").IsUnique().HasFilter("[Status] IN ('Queued', 'Running')");
        b.HasOne(x => x.AnswerBook).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.HasOne<PaperVersion>().WithMany().HasForeignKey(x => x.PaperVersionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.RequestedBy).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.SentForMarkingBy).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ReadAnswerConfiguration : IEntityTypeConfiguration<ReadAnswer>
{
    public void Configure(EntityTypeBuilder<ReadAnswer> b)
    {
        b.ToTable("ReadAnswers", t =>
        {
            // What the AI read is never overwritten; a correction goes beside it.
            t.HasTrigger("TR_ReadAnswers_KeepOriginal");
            t.HasCheckConstraint("CK_ReadAnswers_Confirmed", "[Status] <> 'Confirmed' OR [QuestionId] IS NOT NULL");
            t.HasCheckConstraint("CK_ReadAnswers_NotAnAnswer", "[Status] <> 'NotAnAnswer' OR [QuestionId] IS NULL");
        });
        b.Property(x => x.Pages).HasMaxLength(500);
        b.Property(x => x.ReadingConfidence).HasPrecision(4, 3);
        b.Property(x => x.MappingConfidence).HasPrecision(4, 3);
        b.Property(x => x.Note).HasMaxLength(1000);
        b.Property(x => x.Status).HasMaxLength(20);
        b.HasIndex(x => new { x.ReadingId, x.Sequence }).IsUnique();
        b.HasIndex(x => new { x.ReadingId, x.Status });
        b.HasOne<AnswerReading>().WithMany(x => x.Answers).HasForeignKey(x => x.ReadingId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Question).WithMany().HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Question>().WithMany().HasForeignKey(x => x.SuggestedQuestionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ReviewedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ReadAnswerChangeConfiguration : IEntityTypeConfiguration<ReadAnswerChange>
{
    public void Configure(EntityTypeBuilder<ReadAnswerChange> b)
    {
        b.ToTable("ReadAnswerChanges", t => t.HasTrigger("TR_ReadAnswerChanges_Immutable"));
        b.Property(x => x.FromStatus).HasMaxLength(20);
        b.Property(x => x.ToStatus).HasMaxLength(20);
        b.Property(x => x.Reason).HasMaxLength(500);
        b.HasIndex(x => new { x.ReadAnswerId, x.Id });
        b.HasOne<ReadAnswer>().WithMany().HasForeignKey(x => x.ReadAnswerId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ChangedBy).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Question>().WithMany().HasForeignKey(x => x.FromQuestionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Question>().WithMany().HasForeignKey(x => x.ToQuestionId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class EvaluationSettingsConfiguration : IEntityTypeConfiguration<EvaluationSettings>
{
    public void Configure(EntityTypeBuilder<EvaluationSettings> b)
    {
        b.ToTable("EvaluationSettings", t =>
        {
            t.HasCheckConstraint("CK_EvaluationSettings_Single", $"[Id] = {EvaluationSettings.SingletonId}");
            t.HasCheckConstraint("CK_EvaluationSettings_Confidence", "[ReliableConfidence] >= 0.5 AND [ReliableConfidence] <= 0.99");
        });
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.ReliableConfidence).HasPrecision(3, 2);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UpdatedBy).OnDelete(DeleteBehavior.Restrict);
        b.HasData(new EvaluationSettings { Id = EvaluationSettings.SingletonId });
    }
}
