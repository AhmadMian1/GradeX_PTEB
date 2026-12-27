using GradeX.Domain.Academics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GradeX.Infrastructure.Persistence.Configurations;

internal sealed class AcademicSessionConfiguration : IEntityTypeConfiguration<AcademicSession>
{
    public void Configure(EntityTypeBuilder<AcademicSession> b)
    {
        b.Property(s => s.Name).HasMaxLength(50);
        b.HasIndex(s => s.Name).IsUnique();
        b.ToTable(t => t.HasCheckConstraint("CK_AcademicSessions_Dates", "[EndDate] > [StartDate]"));
    }
}

internal sealed class TechnologyConfiguration : IEntityTypeConfiguration<Technology>
{
    public void Configure(EntityTypeBuilder<Technology> b)
    {
        b.Property(t => t.Code).HasMaxLength(20);
        b.Property(t => t.Name).HasMaxLength(150);
        b.HasIndex(t => t.Code).IsUnique();
        b.HasIndex(t => t.Name).IsUnique();
    }
}

internal sealed class SubjectConfiguration : IEntityTypeConfiguration<Subject>
{
    public void Configure(EntityTypeBuilder<Subject> b)
    {
        b.Property(s => s.Code).HasMaxLength(20);
        b.Property(s => s.Name).HasMaxLength(150);
        b.HasIndex(s => s.Code).IsUnique();
        b.HasIndex(s => s.Name);
        b.ToTable(t => t.HasCheckConstraint("CK_Subjects_Marks", "[MaximumMarks] > 0 AND [PassingMarks] > 0 AND [PassingMarks] <= [MaximumMarks]"));
    }
}

internal sealed class TechnologySubjectConfiguration : IEntityTypeConfiguration<TechnologySubject>
{
    public void Configure(EntityTypeBuilder<TechnologySubject> b)
    {
        b.ToTable("TechnologySubjects");
        b.HasKey(ts => new { ts.TechnologyId, ts.SubjectId });
        b.HasOne(ts => ts.Technology).WithMany(t => t.Subjects).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(ts => ts.Subject).WithMany(s => s.Technologies).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ExaminationConfiguration : IEntityTypeConfiguration<Examination>
{
    public void Configure(EntityTypeBuilder<Examination> b)
    {
        b.Property(e => e.Code).HasMaxLength(30);
        b.Property(e => e.Name).HasMaxLength(200);
        b.Property(e => e.Programme).HasMaxLength(150);
        b.Property(e => e.Board).HasMaxLength(150);
        b.HasIndex(e => e.Code).IsUnique();
        b.HasIndex(e => e.Status);
        b.HasOne(e => e.AcademicSession).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Examinations_Dates", "[EndDate] >= [StartDate]");
            t.HasCheckConstraint("CK_Examinations_Registration", "[IsRegistrationOpen] = 0 OR [Status] = 'Scheduled'");
        });
    }
}

internal sealed class ExaminationSubjectConfiguration : IEntityTypeConfiguration<ExaminationSubject>
{
    public void Configure(EntityTypeBuilder<ExaminationSubject> b)
    {
        b.HasIndex(s => new { s.ExaminationId, s.TechnologyId, s.SubjectId }).IsUnique();
        b.HasOne(s => s.Examination).WithMany(e => e.Subjects).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(s => s.Technology).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.HasOne(s => s.Subject).WithMany().OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CandidateConfiguration : IEntityTypeConfiguration<Candidate>
{
    public void Configure(EntityTypeBuilder<Candidate> b)
    {
        b.Property(c => c.RegistrationNumber).HasMaxLength(30);
        b.Property(c => c.FullName).HasMaxLength(150);
        b.Property(c => c.FatherName).HasMaxLength(150);
        b.HasIndex(c => c.RegistrationNumber).IsUnique();
        b.HasIndex(c => c.FullName);
        b.HasOne(c => c.Technology).WithMany().OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class OfficialRollNumberConfiguration : IEntityTypeConfiguration<OfficialRollNumber>
{
    public void Configure(EntityTypeBuilder<OfficialRollNumber> b)
    {
        b.Property(o => o.RollNumber).HasMaxLength(20);
        b.Property(o => o.RegistrationNumber).HasMaxLength(30);
        b.Property(o => o.CandidateName).HasMaxLength(150);
        b.Property(o => o.FatherName).HasMaxLength(150);
        b.Property(o => o.Centre).HasMaxLength(150);
        b.HasIndex(o => new { o.ExaminationId, o.RollNumber }).IsUnique();
        b.HasIndex(o => new { o.ExaminationId, o.RegistrationNumber }).IsUnique();
        b.HasOne(o => o.Examination).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.HasOne(o => o.Technology).WithMany().OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ExamRegistrationConfiguration : IEntityTypeConfiguration<ExamRegistration>
{
    public void Configure(EntityTypeBuilder<ExamRegistration> b)
    {
        b.Property(r => r.RollNumber).HasMaxLength(20);
        b.HasIndex(r => new { r.ExaminationId, r.RollNumber }).IsUnique();
        b.HasIndex(r => new { r.ExaminationId, r.CandidateId }).IsUnique();
        b.HasOne(r => r.Examination).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.HasOne(r => r.Candidate).WithMany(c => c.Registrations).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(r => r.Technology).WithMany().OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class RegistrationSubjectConfiguration : IEntityTypeConfiguration<RegistrationSubject>
{
    public void Configure(EntityTypeBuilder<RegistrationSubject> b)
    {
        b.HasIndex(s => new { s.RegistrationId, s.ExaminationSubjectId }).IsUnique();
        b.HasOne(s => s.Registration).WithMany(r => r.Subjects).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(s => s.ExaminationSubject).WithMany().OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class PaperConfiguration : IEntityTypeConfiguration<Paper>
{
    public void Configure(EntityTypeBuilder<Paper> b)
    {
        b.Property(p => p.Title).HasMaxLength(200);
        b.Property(p => p.PaperType).HasMaxLength(30);
        b.HasIndex(p => new { p.ExaminationId, p.SubjectId, p.PaperType }).IsUnique();
        b.HasIndex(p => p.ExamDate);
        b.HasOne(p => p.Examination).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.HasOne(p => p.Subject).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t => t.HasCheckConstraint("CK_Papers_Duration", "[DurationMinutes] > 0"));
    }
}

internal sealed class PaperVersionConfiguration : IEntityTypeConfiguration<PaperVersion>
{
    public void Configure(EntityTypeBuilder<PaperVersion> b)
    {
        b.Property(v => v.Instructions).HasMaxLength(4000);
        b.HasVersionIndexes(nameof(PaperVersion.PaperId));
        b.HasOne(v => v.Paper).WithMany(p => p.Versions).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(v => v.SourceUpload).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t => t.HasCheckConstraint("CK_PaperVersions_Duration", "[DurationMinutes] > 0"));
    }
}

internal sealed class PaperPartConfiguration : IEntityTypeConfiguration<PaperPart>
{
    public void Configure(EntityTypeBuilder<PaperPart> b)
    {
        b.Property(p => p.Title).HasMaxLength(200);
        b.Property(p => p.Instructions).HasMaxLength(2000);
        b.HasOne(p => p.PaperVersion).WithMany(v => v.Parts).OnDelete(DeleteBehavior.Cascade);
        b.ToTable(t => t.HasCheckConstraint("CK_PaperParts_Attempt", "[AttemptCount] IS NULL OR [AttemptCount] > 0"));
    }
}

internal sealed class QuestionConfiguration : IEntityTypeConfiguration<Question>
{
    public void Configure(EntityTypeBuilder<Question> b)
    {
        b.Property(q => q.Number).HasMaxLength(10);
        b.Property(q => q.Text).HasMaxLength(4000);
        b.Property(q => q.ChoiceGroup).HasMaxLength(20);
        b.Property(q => q.ReviewReason).HasMaxLength(500);
        b.Property(q => q.Confidence).HasPrecision(4, 3);
        b.HasOne(q => q.Part).WithMany(p => p.Questions).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(q => q.Parent).WithMany(q => q.Children).OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Questions_Marks", "[MaximumMarks] >= 0");
            t.HasCheckConstraint("CK_Questions_Attempt", "[AttemptCount] IS NULL OR [AttemptCount] > 0");
        });
    }
}

internal sealed class AnswerKeyConfiguration : IEntityTypeConfiguration<AnswerKey>
{
    public void Configure(EntityTypeBuilder<AnswerKey> b)
    {
        b.HasVersionIndexes(nameof(AnswerKey.PaperVersionId));
        b.HasOne(k => k.PaperVersion).WithMany().OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AnswerKeyItemConfiguration : IEntityTypeConfiguration<AnswerKeyItem>
{
    public void Configure(EntityTypeBuilder<AnswerKeyItem> b)
    {
        b.ToTable("AnswerKeyItems");
        b.Property(i => i.ModelAnswer).HasMaxLength(8000);
        b.Property(i => i.Solution).HasMaxLength(8000);
        b.Property(i => i.DiagramRequirements).HasMaxLength(4000);
        b.Property(i => i.PartialMarks).HasMaxLength(4000);
        b.Property(i => i.Unit).HasMaxLength(30);
        b.Property(i => i.NumericalAnswer).HasPrecision(18, 6);
        b.HasIndex(i => new { i.AnswerKeyId, i.QuestionId }).IsUnique();
        b.HasOne(i => i.AnswerKey).WithMany(k => k.Items).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(i => i.Question).WithMany().OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AnswerKeyFileConfiguration : IEntityTypeConfiguration<AnswerKeyFile>
{
    public void Configure(EntityTypeBuilder<AnswerKeyFile> b)
    {
        b.Property(f => f.FileName).HasMaxLength(200);
        b.Property(f => f.ContentType).HasMaxLength(50);
        b.Property(f => f.Sha256).HasMaxLength(64).IsFixedLength().IsUnicode(false);
        b.Property(f => f.StorageKey).HasMaxLength(100);
        b.Property(f => f.Error).HasMaxLength(500);
        b.Property(f => f.Engine).HasMaxLength(200);
        b.Property(f => f.MeanConfidence).HasPrecision(4, 3);
        b.HasIndex(f => new { f.AnswerKeyId, f.Sha256 }).IsUnique();
        b.HasIndex(f => f.Status);
        b.HasOne(f => f.AnswerKey).WithMany().OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AnswerKeySuggestionConfiguration : IEntityTypeConfiguration<AnswerKeySuggestion>
{
    public void Configure(EntityTypeBuilder<AnswerKeySuggestion> b)
    {
        b.Property(s => s.Text).HasMaxLength(8000);
        b.Property(s => s.Unit).HasMaxLength(30);
        b.Property(s => s.Note).HasMaxLength(300);
        b.Property(s => s.NumericalAnswer).HasPrecision(18, 6);
        b.Property(s => s.Confidence).HasPrecision(4, 3);
        b.HasIndex(s => new { s.FileId, s.QuestionId }).IsUnique();
        b.HasOne(s => s.File).WithMany(f => f.Suggestions).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(s => s.Question).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.HasOne<GradeX.Domain.Identity.User>().WithMany().HasForeignKey(s => s.UsedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class MarkingRubricConfiguration : IEntityTypeConfiguration<MarkingRubric>
{
    public void Configure(EntityTypeBuilder<MarkingRubric> b)
    {
        b.HasVersionIndexes(nameof(MarkingRubric.PaperVersionId));
        b.Property(r => r.Instructions).HasMaxLength(4000);
        b.HasOne(r => r.PaperVersion).WithMany().OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class RubricItemConfiguration : IEntityTypeConfiguration<RubricItem>
{
    public void Configure(EntityTypeBuilder<RubricItem> b)
    {
        b.ToTable("RubricItems");
        b.Property(i => i.PartialMarkingRules).HasMaxLength(4000);
        b.Property(i => i.ZeroMarkConditions).HasMaxLength(2000);
        b.Property(i => i.NumericalTolerance).HasPrecision(18, 6);
        b.HasIndex(i => new { i.RubricId, i.QuestionId }).IsUnique();
        b.HasOne(i => i.Rubric).WithMany(r => r.Items).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(i => i.Question).WithMany().OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class RubricPointConfiguration : IEntityTypeConfiguration<RubricPoint>
{
    public void Configure(EntityTypeBuilder<RubricPoint> b)
    {
        b.ToTable("RubricPoints", t => t.HasCheckConstraint("CK_RubricPoints_Marks", "[Marks] > 0"));
        b.Property(p => p.Description).HasMaxLength(1000);
        b.Property(p => p.Evidence).HasMaxLength(1000);
        b.HasOne(p => p.RubricItem).WithMany(i => i.Points).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ExaminerAssignmentConfiguration : IEntityTypeConfiguration<ExaminerAssignment>
{
    public void Configure(EntityTypeBuilder<ExaminerAssignment> b)
    {
        b.HasIndex(a => new { a.ExaminerId, a.PaperVersionId }).IsUnique().HasFilter("[Status] <> 'Cancelled'");
        b.HasOne(a => a.Examiner).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.HasOne(a => a.PaperVersion).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t => t.HasCheckConstraint("CK_ExaminerAssignments_Workload", "[Workload] > 0"));
    }
}

internal sealed class AnswerBookAllocationConfiguration : IEntityTypeConfiguration<AnswerBookAllocation>
{
    public void Configure(EntityTypeBuilder<AnswerBookAllocation> b)
    {
        // One candidate's paper goes to one examiner.
        b.HasIndex(a => new { a.RegistrationSubjectId, a.PaperId }).IsUnique();
        b.HasOne(a => a.Assignment).WithMany(x => x.Allocations).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(a => a.RegistrationSubject).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.HasOne(a => a.Paper).WithMany().OnDelete(DeleteBehavior.Restrict);
    }
}

internal static class VersionedDocumentConfiguration
{
    /// <summary>Version numbers are unique, at most one version is in progress and one is approved, and nobody approves what they submitted.</summary>
    public static void HasVersionIndexes<T>(this EntityTypeBuilder<T> b, string owner) where T : VersionedDocument
    {
        var table = b.Metadata.ClrType.Name;
        b.HasIndex([owner, nameof(VersionedDocument.VersionNumber)], $"UX_{table}_Number").IsUnique();
        b.HasIndex([owner], $"UX_{table}_Draft").IsUnique().HasFilter("[Status] IN ('Draft', 'Submitted')");
        b.HasIndex([owner], $"UX_{table}_Approved").IsUnique().HasFilter("[Status] = 'Approved'");
        b.ToTable(t => t.HasCheckConstraint($"CK_{table}_SeparateApproval", "[ApprovedBy] IS NULL OR [SubmittedBy] IS NULL OR [ApprovedBy] <> [SubmittedBy]"));
    }
}

internal sealed class DocumentEventConfiguration : IEntityTypeConfiguration<DocumentEvent>
{
    public void Configure(EntityTypeBuilder<DocumentEvent> b)
    {
        b.Property(e => e.Description).HasMaxLength(500);
        b.Property(e => e.Comment).HasMaxLength(1000);
        b.HasOne(e => e.User).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.HasOne<PaperVersion>().WithMany(v => v.Events).HasForeignKey(e => e.PaperVersionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<AnswerKey>().WithMany(k => k.Events).HasForeignKey(e => e.AnswerKeyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MarkingRubric>().WithMany(r => r.Events).HasForeignKey(e => e.MarkingRubricId).OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t =>
        {
            t.HasTrigger("TR_DocumentEvents_Immutable");
            t.HasCheckConstraint("CK_DocumentEvents_OneDocument",
                "(CASE WHEN [PaperVersionId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [AnswerKeyId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [MarkingRubricId] IS NULL THEN 0 ELSE 1 END) = 1");
        });
    }
}
