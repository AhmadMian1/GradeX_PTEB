using GradeX.Domain.Academics;
using GradeX.Domain.Results;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GradeX.Infrastructure.Persistence.Configurations;

internal sealed class ResultBatchConfiguration : IEntityTypeConfiguration<ResultBatch>
{
    public void Configure(EntityTypeBuilder<ResultBatch> b)
    {
        b.ToTable("ResultBatches", t => t.HasCheckConstraint("CK_ResultBatches_Discarded", "[Status] <> 'Discarded' OR [DiscardReason] IS NOT NULL"));
        b.Property(x => x.Number).HasMaxLength(20);
        b.HasIndex(x => x.Number).IsUnique().HasFilter("[Number] <> ''");
        b.HasIndex(x => new { x.ExaminationId, x.Status });
        b.Property(x => x.DiscardReason).HasMaxLength(1000);
        b.HasOne(x => x.Examination).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Technology).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Compiler).WithMany().HasForeignKey(x => x.CompiledBy).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CandidateResultConfiguration : IEntityTypeConfiguration<CandidateResult>
{
    public void Configure(EntityTypeBuilder<CandidateResult> b)
    {
        b.ToTable("CandidateResults", t =>
        {
            t.HasCheckConstraint("CK_CandidateResults_Marks", "[ObtainedMarks] IS NULL OR ([ObtainedMarks] >= 0 AND [ObtainedMarks] <= [MaximumMarks])");
            t.HasCheckConstraint("CK_CandidateResults_Percentage", "[Percentage] IS NULL OR ([Percentage] >= 0 AND [Percentage] <= 100)");
        });
        b.Property(x => x.MaximumMarks).HasPrecision(8, 2);
        b.Property(x => x.ObtainedMarks).HasPrecision(8, 2);
        b.Property(x => x.Percentage).HasPrecision(7, 4);
        // One result per registration in a batch.
        b.HasIndex(x => new { x.BatchId, x.RegistrationId }).IsUnique();
        b.HasIndex(x => x.RegistrationId);
        b.HasOne(x => x.Batch).WithMany(x => x.Results).HasForeignKey(x => x.BatchId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Registration).WithMany().OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CandidateSubjectResultConfiguration : IEntityTypeConfiguration<CandidateSubjectResult>
{
    public void Configure(EntityTypeBuilder<CandidateSubjectResult> b)
    {
        b.ToTable("CandidateSubjectResults", t =>
            t.HasCheckConstraint("CK_CandidateSubjectResults_Marks", "[ObtainedMarks] IS NULL OR [ObtainedMarks] >= 0"));
        b.Property(x => x.Note).HasMaxLength(500);
        b.HasIndex(x => new { x.CandidateResultId, x.RegistrationSubjectId }).IsUnique();
        b.HasIndex(x => x.MarkSheetId);
        b.HasOne<CandidateResult>().WithMany(x => x.Subjects).HasForeignKey(x => x.CandidateResultId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.RegistrationSubject).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.ExaminationSubject).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.MarkSheet).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.AnswerBook).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Domain.Identity.User>().WithMany().HasForeignKey(x => x.ApprovedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ResultValidationRunConfiguration : IEntityTypeConfiguration<ResultValidationRun>
{
    public void Configure(EntityTypeBuilder<ResultValidationRun> b)
    {
        b.ToTable("ResultValidationRuns");
        b.HasIndex(x => new { x.BatchId, x.RunAt });
        b.HasOne(x => x.Batch).WithMany().HasForeignKey(x => x.BatchId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Domain.Identity.User>().WithMany().HasForeignKey(x => x.RunBy).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ResultValidationExceptionConfiguration : IEntityTypeConfiguration<ResultValidationException>
{
    public void Configure(EntityTypeBuilder<ResultValidationException> b)
    {
        b.ToTable("ResultValidationExceptions");
        b.Property(x => x.Check).HasMaxLength(30);
        b.Property(x => x.Category).HasMaxLength(30);
        b.Property(x => x.Message).HasMaxLength(500);
        b.HasIndex(x => new { x.RunId, x.Category });
        b.Property(x => x.RollNumber).HasMaxLength(30);
        b.Property(x => x.SubjectCode).HasMaxLength(30);
        b.HasOne<ResultValidationRun>().WithMany(x => x.Exceptions).HasForeignKey(x => x.RunId).OnDelete(DeleteBehavior.Cascade);
    }
}
