using GradeX.Domain.Academics;
using GradeX.Domain.Identity;
using GradeX.Domain.Scanning;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GradeX.Infrastructure.Persistence.Configurations;

internal sealed class ScanningBatchConfiguration : IEntityTypeConfiguration<ScanningBatch>
{
    public void Configure(EntityTypeBuilder<ScanningBatch> b)
    {
        b.ToTable("ScanningBatches", t => t.HasCheckConstraint("CK_ScanningBatches_Closed", "[Status] <> 'Closed' OR [ClosedAt] IS NOT NULL"));
        b.Property(x => x.BatchNumber).HasMaxLength(30);
        b.Property(x => x.Centre).HasMaxLength(100);
        b.Property(x => x.Description).HasMaxLength(500);
        b.HasIndex(x => x.BatchNumber).IsUnique();
        b.HasIndex(x => new { x.ExaminationId, x.Status });
        b.HasOne(x => x.Examination).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Paper).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Technology).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Operator).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ClosedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ScannedFileConfiguration : IEntityTypeConfiguration<ScannedFile>
{
    public void Configure(EntityTypeBuilder<ScannedFile> b)
    {
        b.Property(x => x.FileName).HasMaxLength(200);
        b.Property(x => x.ContentType).HasMaxLength(50);
        b.Property(x => x.Sha256).HasMaxLength(64).IsFixedLength().IsUnicode(false);
        b.Property(x => x.StorageKey).HasMaxLength(100);
        b.Property(x => x.Error).HasMaxLength(500);
        b.Property(x => x.PageBarcode).HasMaxLength(60);
        b.Property(x => x.Kind).HasDefaultValue(ScannedFileKind.Book).HasSentinel(ScannedFileKind.Book);
        b.Property(x => x.FromPage).HasDefaultValue(1);
        // The same scan cannot be uploaded twice; a removed one can be uploaded again. Rows that share a stored file differ by page.
        b.HasIndex(x => new { x.Sha256, x.Kind, x.FromPage }).IsUnique().HasFilter("[Status] <> 'Removed'");
        b.HasIndex(x => x.SourceFileId);
        b.HasOne(x => x.SourceFile).WithMany().HasForeignKey(x => x.SourceFileId).OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t => t.HasCheckConstraint("CK_ScannedFiles_Pages", "[FromPage] >= 1 AND [PageCount] >= 0"));
        b.HasIndex(x => new { x.BatchId, x.Status });
        b.HasOne(x => x.Batch).WithMany(x => x.Files).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.AnswerBook).WithMany(x => x.Files).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AnswerBookConfiguration : IEntityTypeConfiguration<AnswerBook>
{
    public void Configure(EntityTypeBuilder<AnswerBook> b)
    {
        b.ToTable("AnswerBooks", t =>
        {
            t.HasCheckConstraint("CK_AnswerBooks_Pages", "[PageCount] >= 0 AND [WrittenPages] >= 0 AND [BlankPages] >= 0 AND [UnaccountedPages] >= 0 AND [WrittenPages] + [BlankPages] + [UnaccountedPages] = [PageCount]");
            t.HasCheckConstraint("CK_AnswerBooks_Approved", "[Status] NOT IN ('Approved', 'ReadyForEvaluation') OR ([ApprovedAt] IS NOT NULL AND [ApprovedBy] IS NOT NULL AND [BarcodeInventoryId] IS NOT NULL AND [RegistrationSubjectId] IS NOT NULL AND [PaperVersionId] IS NOT NULL)");
            // Separate approval: whoever uploaded the scan can never approve it.
            t.HasCheckConstraint("CK_AnswerBooks_SeparateApproval", "[ApprovedBy] IS NULL OR [CreatedBy] IS NULL OR [ApprovedBy] <> [CreatedBy]");
            t.HasCheckConstraint("CK_AnswerBooks_Rejected", "[Status] <> 'Rejected' OR ([RejectedAt] IS NOT NULL AND [RejectedBy] IS NOT NULL)");
        });
        b.Property(x => x.Code).HasMaxLength(30);
        b.Property(x => x.Status).HasMaxLength(40);
        b.Property(x => x.StatusReason).HasMaxLength(500);
        b.Property(x => x.BarcodeSerial).HasMaxLength(40);
        b.Property(x => x.BarcodeValidation).HasMaxLength(30);
        b.Property(x => x.RollNumber).HasMaxLength(20);
        b.Property(x => x.InventoryStatus).HasMaxLength(30);
        b.Property(x => x.InventoryNote).HasMaxLength(500);
        b.HasIndex(x => x.Code).IsUnique();
        b.HasIndex(x => new { x.BatchId, x.Status });
        b.HasIndex(x => new { x.ExaminationId, x.Status });
        b.HasIndex(x => x.RollNumber);
        // One active book per physical barcode, and per candidate and subject.
        b.HasIndex(x => x.BarcodeInventoryId).IsUnique().HasFilter("[BarcodeInventoryId] IS NOT NULL AND [Status] <> 'Rejected'");
        b.HasIndex(x => x.RegistrationSubjectId).IsUnique().HasFilter("[RegistrationSubjectId] IS NOT NULL AND [Status] <> 'Rejected'");
        b.HasOne(x => x.Batch).WithMany(x => x.AnswerBooks).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Examination>().WithMany().HasForeignKey(x => x.ExaminationId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Paper).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.BarcodeInventory).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Registration).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Candidate).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.RegistrationSubject).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.PaperVersion).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ApprovedBy).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.RejectedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class BarcodeInventoryConfiguration : IEntityTypeConfiguration<BarcodeInventoryItem>
{
    public void Configure(EntityTypeBuilder<BarcodeInventoryItem> b)
    {
        b.ToTable("BarcodeInventory", t => t.HasCheckConstraint("CK_BarcodeInventory_Voided", "[Status] <> 'Voided' OR [VoidReason] IS NOT NULL"));
        b.Property(x => x.Serial).HasMaxLength(40);
        b.Property(x => x.Centre).HasMaxLength(100);
        b.Property(x => x.VoidReason).HasMaxLength(500);
        // A physical serial is printed once, for one examination.
        b.HasIndex(x => x.Serial).IsUnique();
        b.HasIndex(x => new { x.ExaminationId, x.Status });
        b.HasOne(x => x.Examination).WithMany().OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AnswerBookBarcodeConfiguration : IEntityTypeConfiguration<AnswerBookBarcode>
{
    public void Configure(EntityTypeBuilder<AnswerBookBarcode> b)
    {
        b.ToTable("AnswerBookBarcodes", t => t.HasTrigger("TR_AnswerBookBarcodes_Immutable"));
        b.Property(x => x.Serial).HasMaxLength(40);
        b.Property(x => x.Confidence).HasPrecision(4, 3);
        b.Property(x => x.Format).HasMaxLength(30);
        b.Property(x => x.ImageKey).HasMaxLength(100);
        b.Property(x => x.Evidence).HasMaxLength(500);
        b.Property(x => x.Validation).HasMaxLength(30);
        b.Property(x => x.Reason).HasMaxLength(500);
        b.HasIndex(x => x.Serial);
        b.HasOne<AnswerBook>().WithMany(x => x.Barcodes).HasForeignKey(x => x.AnswerBookId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CoverExtractionConfiguration : IEntityTypeConfiguration<CoverExtraction>
{
    public void Configure(EntityTypeBuilder<CoverExtraction> b)
    {
        b.Property(x => x.Engine).HasMaxLength(100);
        b.Property(x => x.MeanConfidence).HasPrecision(4, 3);
        b.HasOne<AnswerBook>().WithMany(x => x.CoverExtractions).HasForeignKey(x => x.AnswerBookId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CoverFieldValueConfiguration : IEntityTypeConfiguration<CoverFieldValue>
{
    public void Configure(EntityTypeBuilder<CoverFieldValue> b)
    {
        b.ToTable("CoverFields");
        b.Property(x => x.Field).HasMaxLength(30);
        b.Property(x => x.Value).HasMaxLength(300);
        b.Property(x => x.ExtractedValue).HasMaxLength(300);
        b.Property(x => x.Confidence).HasPrecision(4, 3);
        b.Property(x => x.Evidence).HasMaxLength(500);
        b.Property(x => x.ImageKey).HasMaxLength(100);
        b.HasIndex(x => new { x.AnswerBookId, x.Field }).IsUnique();
        b.HasOne<AnswerBook>().WithMany(x => x.CoverFields).HasForeignKey(x => x.AnswerBookId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ConfirmedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CoverFieldCorrectionConfiguration : IEntityTypeConfiguration<CoverFieldCorrection>
{
    public void Configure(EntityTypeBuilder<CoverFieldCorrection> b)
    {
        b.ToTable("CoverFieldCorrections", t =>
        {
            t.HasTrigger("TR_CoverFieldCorrections_Immutable");
            // A person who changes a value read from the cover must say why.
            t.HasCheckConstraint("CK_CoverFieldCorrections_Reason", "[Type] <> 'Corrected' OR [UserId] IS NULL OR [Reason] IS NOT NULL");
        });
        b.Property(x => x.Field).HasMaxLength(30);
        b.Property(x => x.OldValue).HasMaxLength(300);
        b.Property(x => x.NewValue).HasMaxLength(300);
        b.Property(x => x.OriginalConfidence).HasPrecision(4, 3);
        b.Property(x => x.Reason).HasMaxLength(500);
        b.HasIndex(x => new { x.AnswerBookId, x.Field });
        b.HasOne<AnswerBook>().WithMany(x => x.CoverCorrections).HasForeignKey(x => x.AnswerBookId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class BookletVerificationRecordConfiguration : IEntityTypeConfiguration<BookletVerificationRecord>
{
    public void Configure(EntityTypeBuilder<BookletVerificationRecord> b)
    {
        b.Property(x => x.Findings).HasMaxLength(8000);
        b.HasIndex(x => new { x.AnswerBookId, x.Id });
        b.HasOne<AnswerBook>().WithMany(x => x.Verifications).HasForeignKey(x => x.AnswerBookId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.RequestedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AnswerBookPageConfiguration : IEntityTypeConfiguration<AnswerBookPage>
{
    public void Configure(EntityTypeBuilder<AnswerBookPage> b)
    {
        b.ToTable("AnswerBookPages", t =>
        {
            t.HasCheckConstraint("CK_AnswerBookPages_Sequence", "[ScanSequence] > 0 AND [FilePage] > 0");
            t.HasCheckConstraint("CK_AnswerBookPages_Rotation", "[RotationDegrees] IN (0, 90, 180, 270)");
        });
        b.Property(x => x.Classification).HasMaxLength(30);
        b.Property(x => x.Confidence).HasPrecision(4, 3);
        b.Property(x => x.InkCoverage).HasPrecision(5, 4);
        b.Property(x => x.Sharpness).HasPrecision(9, 1);
        b.Property(x => x.Contrast).HasPrecision(5, 1);
        b.Property(x => x.Fingerprint).HasMaxLength(64).IsUnicode(false);
        b.Property(x => x.ThumbnailKey).HasMaxLength(100);
        b.Property(x => x.Note).HasMaxLength(500);
        b.Property(x => x.BarcodeValue).HasMaxLength(60);
        b.Property(x => x.BarcodeStatus).HasDefaultValue(PageBarcodeStatus.NotChecked).HasSentinel(PageBarcodeStatus.NotChecked);
        b.HasIndex(x => new { x.AnswerBookId, x.ScanSequence }).IsUnique();
        b.HasIndex(x => x.Classification);
        b.HasOne<AnswerBook>().WithMany(x => x.Pages).HasForeignKey(x => x.AnswerBookId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.ScannedFile).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.HasOne<AnswerBookPage>().WithMany().HasForeignKey(x => x.DuplicateOfPageId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ReviewedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class PageClassificationChangeConfiguration : IEntityTypeConfiguration<PageClassificationChange>
{
    public void Configure(EntityTypeBuilder<PageClassificationChange> b)
    {
        b.ToTable("PageClassifications", t =>
        {
            t.HasTrigger("TR_PageClassifications_Immutable");
            t.HasCheckConstraint("CK_PageClassifications_Reason", "[Source] <> 'Person' OR ([UserId] IS NOT NULL AND [Reason] IS NOT NULL)");
        });
        b.Property(x => x.OldClassification).HasMaxLength(30);
        b.Property(x => x.NewClassification).HasMaxLength(30);
        b.Property(x => x.Confidence).HasPrecision(4, 3);
        b.Property(x => x.Reason).HasMaxLength(500);
        b.HasIndex(x => x.PageId);
        b.HasIndex(x => x.AnswerBookId);
        b.HasOne<AnswerBookPage>().WithMany().HasForeignKey(x => x.PageId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<AnswerBook>().WithMany().HasForeignKey(x => x.AnswerBookId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class PageAnomalyConfiguration : IEntityTypeConfiguration<PageAnomaly>
{
    public void Configure(EntityTypeBuilder<PageAnomaly> b)
    {
        b.ToTable("PageAnomalies", t => t.HasCheckConstraint("CK_PageAnomalies_Resolved", "[Status] <> 'Resolved' OR [ResolvedAt] IS NOT NULL"));
        b.Property(x => x.Type).HasMaxLength(30);
        b.Property(x => x.Description).HasMaxLength(500);
        b.Property(x => x.Resolution).HasMaxLength(500);
        b.HasIndex(x => new { x.AnswerBookId, x.Status });
        b.HasOne<AnswerBook>().WithMany(x => x.Anomalies).HasForeignKey(x => x.AnswerBookId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<AnswerBookPage>().WithMany().HasForeignKey(x => x.PageId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ResolvedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class BookletExceptionConfiguration : IEntityTypeConfiguration<BookletException>
{
    public void Configure(EntityTypeBuilder<BookletException> b)
    {
        b.ToTable("BookletExceptions", t =>
        {
            t.HasCheckConstraint("CK_BookletExceptions_Resolved", "[Status] <> 'Resolved' OR ([ResolvedAt] IS NOT NULL AND [Resolution] IS NOT NULL)");
            // Accepting or rejecting is a decision; it needs a person and a reason.
            t.HasCheckConstraint("CK_BookletExceptions_Reason", "[Resolution] IS NULL OR [Resolution] = 'Corrected' OR ([ResolvedBy] IS NOT NULL AND [ResolutionNote] IS NOT NULL)");
        });
        b.Property(x => x.Type).HasMaxLength(40);
        b.Property(x => x.Field).HasMaxLength(30);
        b.Property(x => x.Description).HasMaxLength(500);
        b.Property(x => x.Expected).HasMaxLength(300);
        b.Property(x => x.Found).HasMaxLength(300);
        b.Property(x => x.ResolutionNote).HasMaxLength(500);
        b.HasIndex(x => new { x.Status, x.Severity, x.Type });
        b.HasIndex(x => new { x.AnswerBookId, x.Status });
        b.HasOne(x => x.AnswerBook).WithMany(x => x.Exceptions).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<AnswerBookPage>().WithMany().HasForeignKey(x => x.PageId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<PageAnomaly>().WithMany().HasForeignKey(x => x.AnomalyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ResolvedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class BookletApprovalRecordConfiguration : IEntityTypeConfiguration<BookletApprovalRecord>
{
    public void Configure(EntityTypeBuilder<BookletApprovalRecord> b)
    {
        b.ToTable("BookletApprovalRecords", t =>
        {
            t.HasTrigger("TR_BookletApprovalRecords_Immutable");
            t.HasCheckConstraint("CK_BookletApprovalRecords_Comment", "[Decision] = 'Approved' OR [Comment] IS NOT NULL");
        });
        b.Property(x => x.Comment).HasMaxLength(1000);
        b.Property(x => x.Checklist).HasMaxLength(4000);
        b.HasIndex(x => x.AnswerBookId);
        b.HasOne<AnswerBook>().WithMany(x => x.Approvals).HasForeignKey(x => x.AnswerBookId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.DecidedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ProcessingJobConfiguration : IEntityTypeConfiguration<ProcessingJob>
{
    public void Configure(EntityTypeBuilder<ProcessingJob> b)
    {
        b.Property(x => x.Engine).HasMaxLength(100);
        b.Property(x => x.Error).HasMaxLength(500);
        b.HasIndex(x => x.Status);
        b.HasOne(x => x.AnswerBook).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.RequestedBy).OnDelete(DeleteBehavior.Restrict);
    }
}
