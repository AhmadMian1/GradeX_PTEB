using GradeX.Domain.Academics;
using GradeX.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GradeX.Infrastructure.Persistence.Configurations;

internal sealed class PaperUploadConfiguration : IEntityTypeConfiguration<PaperUpload>
{
    public void Configure(EntityTypeBuilder<PaperUpload> b)
    {
        b.Property(u => u.FileName).HasMaxLength(200);
        b.Property(u => u.ContentType).HasMaxLength(50);
        b.Property(u => u.Sha256).HasMaxLength(64).IsFixedLength().IsUnicode(false);
        b.Property(u => u.StorageKey).HasMaxLength(100);
        b.Property(u => u.Error).HasMaxLength(500);
        b.HasIndex(u => u.Status);
        b.HasIndex(u => u.Sha256);
        b.HasOne(u => u.Paper).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t => t.HasCheckConstraint("CK_PaperUploads_Verified", "[Status] <> 'Verified' OR ([VerifiedAt] IS NOT NULL AND [VerifiedBy] IS NOT NULL)"));
    }
}

internal sealed class PaperUploadFieldConfiguration : IEntityTypeConfiguration<PaperUploadField>
{
    public void Configure(EntityTypeBuilder<PaperUploadField> b)
    {
        b.Property(f => f.Value).HasMaxLength(4000);
        b.Property(f => f.ExtractedValue).HasMaxLength(4000);
        b.Property(f => f.Evidence).HasMaxLength(500);
        b.Property(f => f.Confidence).HasPrecision(4, 3);
        b.HasIndex(f => new { f.PaperUploadId, f.Field }).IsUnique();
        b.HasOne<PaperUpload>().WithMany(u => u.Fields).HasForeignKey(f => f.PaperUploadId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class PaperFieldChangeConfiguration : IEntityTypeConfiguration<PaperFieldChange>
{
    public void Configure(EntityTypeBuilder<PaperFieldChange> b)
    {
        b.Property(c => c.OldValue).HasMaxLength(4000);
        b.Property(c => c.NewValue).HasMaxLength(4000);
        b.Property(c => c.Confidence).HasPrecision(4, 3);
        b.HasOne<PaperUpload>().WithMany(u => u.Changes).HasForeignKey(c => c.PaperUploadId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t => t.HasTrigger("TR_PaperFieldChanges_Immutable"));
    }
}

internal sealed class PaperExtractionConfiguration : IEntityTypeConfiguration<PaperExtraction>
{
    public void Configure(EntityTypeBuilder<PaperExtraction> b)
    {
        b.Property(e => e.Engine).HasMaxLength(100);
        b.Property(e => e.Error).HasMaxLength(500);
        b.Property(e => e.MeanConfidence).HasPrecision(4, 3);
        b.HasIndex(e => e.Status);
        b.HasOne(e => e.PaperUpload).WithMany(u => u.Extractions).OnDelete(DeleteBehavior.Restrict);
    }
}
