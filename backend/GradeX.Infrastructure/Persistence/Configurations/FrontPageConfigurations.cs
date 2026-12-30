using GradeX.Domain.FrontPages;
using GradeX.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GradeX.Infrastructure.Persistence.Configurations;

internal sealed class FrontPageScanConfiguration : IEntityTypeConfiguration<FrontPageScan>
{
    public const string LockTrigger = "TR_FrontPageScans_Locked";

    public void Configure(EntityTypeBuilder<FrontPageScan> b)
    {
        b.ToTable("FrontPageScans", t =>
        {
            t.HasTrigger(LockTrigger);
            t.HasCheckConstraint("CK_FrontPageScans_Saved",
                "[Status] <> 'Saved' OR ([SavedAt] IS NOT NULL AND [RollNumber] IS NOT NULL AND ([Barcode] IS NOT NULL OR [SerialNumber] IS NOT NULL))");
            t.HasCheckConstraint("CK_FrontPageScans_Cancelled", "[Status] <> 'Cancelled' OR [CancelledAt] IS NOT NULL");
        });
        b.Property(x => x.Number).HasMaxLength(20);
        b.HasIndex(x => x.Number).IsUnique().HasFilter("[Number] <> ''");
        b.Property(x => x.FileName).HasMaxLength(200);
        b.Property(x => x.ContentType).HasMaxLength(50);
        b.Property(x => x.Sha256).HasMaxLength(64).IsFixedLength().IsUnicode(false);
        b.Property(x => x.StorageKey).HasMaxLength(100);
        b.Property(x => x.Engine).HasMaxLength(100);
        b.Property(x => x.ReadError).HasMaxLength(500);
        b.Property(x => x.Barcode).HasMaxLength(60);
        b.Property(x => x.SerialNumber).HasMaxLength(60);
        b.Property(x => x.RollNumber).HasMaxLength(20);
        b.Property(x => x.SubjectCode).HasMaxLength(30);
        b.Property(x => x.CancelReason).HasMaxLength(500);

        // One answer book, one saved front page; the same image is never open or saved twice.
        b.HasIndex(x => x.Barcode).IsUnique().HasFilter("[Status] = 'Saved' AND [Barcode] IS NOT NULL").HasDatabaseName("UX_FrontPageScans_SavedBarcode");
        b.HasIndex(x => x.SerialNumber).IsUnique().HasFilter("[Status] = 'Saved' AND [SerialNumber] IS NOT NULL").HasDatabaseName("UX_FrontPageScans_SavedSerial");
        b.HasIndex(x => x.Sha256).IsUnique().HasFilter("[Status] <> 'Cancelled'").HasDatabaseName("UX_FrontPageScans_OpenImage");
        b.HasIndex(x => new { x.RollNumber, x.SubjectCode });
        b.HasIndex(x => new { x.Status, x.CreatedAt });

        b.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.SavedBy).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.CancelledBy).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Fields).WithOne().HasForeignKey(x => x.FrontPageScanId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class FrontPageFieldValueConfiguration : IEntityTypeConfiguration<FrontPageFieldValue>
{
    public const string LockTrigger = "TR_FrontPageFieldValues_Locked";

    public void Configure(EntityTypeBuilder<FrontPageFieldValue> b)
    {
        b.ToTable("FrontPageFieldValues", t =>
        {
            t.HasTrigger(LockTrigger);
            t.HasCheckConstraint("CK_FrontPageFieldValues_Confidence", "[Confidence] >= 0 AND [Confidence] <= 1");
        });
        b.Property(x => x.Field).HasMaxLength(30);
        b.Property(x => x.ExtractedValue).HasMaxLength(300);
        b.Property(x => x.Value).HasMaxLength(300);
        b.Property(x => x.Evidence).HasMaxLength(500);
        b.HasIndex(x => new { x.FrontPageScanId, x.Field }).IsUnique();
    }
}

internal sealed class UserPermissionConfiguration : IEntityTypeConfiguration<UserPermission>
{
    public void Configure(EntityTypeBuilder<UserPermission> b)
    {
        b.HasKey(x => new { x.UserId, x.PermissionId });
        b.HasIndex(x => x.PermissionId);
        var ids = Permissions.All.ToDictionary(p => p.Code, p => p.Id);
        // An Exam Admin can never be given an approval or account management, whatever is ticked.
        b.ToTable(t => t.HasCheckConstraint("CK_UserPermissions_NeverSuperAdminOnly",
            $"[PermissionId] NOT IN ({string.Join(", ", Permissions.SuperAdminOnly.Select(code => ids[code]))})"));
        b.HasOne(x => x.User).WithMany(u => u.GrantedPermissions).HasForeignKey(x => x.UserId);
        b.HasOne(x => x.Permission).WithMany().HasForeignKey(x => x.PermissionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.GrantedBy).OnDelete(DeleteBehavior.Restrict);
    }
}
