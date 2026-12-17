using GradeX.Domain.Auditing;
using GradeX.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GradeX.Infrastructure.Persistence.Configurations;

internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public const string ImmutableTrigger = "TR_AuditLogs_Immutable";

    public void Configure(EntityTypeBuilder<AuditLog> b)
    {
        b.ToTable(t => t.HasTrigger(ImmutableTrigger));
        b.Property(a => a.Action).HasMaxLength(60);
        b.Property(a => a.ActorName).HasMaxLength(100);
        b.Property(a => a.EntityType).HasMaxLength(60);
        b.Property(a => a.EntityId).HasMaxLength(60);
        b.Property(a => a.Description).HasMaxLength(500);
        b.Property(a => a.IpAddress).HasMaxLength(45);
        b.Property(a => a.UserAgent).HasMaxLength(300);

        b.HasOne<User>().WithMany().HasForeignKey(a => a.ActorUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(a => a.TargetUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(a => a.ActorUserId);
        b.HasIndex(a => a.TargetUserId);
        b.HasIndex(a => new { a.Action, a.OccurredAt });
        b.HasIndex(a => a.OccurredAt);
    }
}
