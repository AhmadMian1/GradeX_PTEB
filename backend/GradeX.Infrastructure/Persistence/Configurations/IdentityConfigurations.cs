using GradeX.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GradeX.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> b)
    {
        b.Property(u => u.Username).HasMaxLength(50);
        b.Property(u => u.FullName).HasMaxLength(150);
        b.Property(u => u.Email).HasMaxLength(256);
        b.Property(u => u.PhoneNumber).HasMaxLength(20);
        b.Property(u => u.PasswordHash).HasMaxLength(500);
        b.Property(u => u.MfaSecretEncrypted).HasMaxLength(500);
        b.HasIndex(u => u.Username).IsUnique();
        b.HasIndex(u => u.Email).IsUnique();
        b.HasIndex(u => u.FullName);
    }
}

internal sealed class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    private static readonly DateTime SeededAt = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public void Configure(EntityTypeBuilder<Role> b)
    {
        // Ids below 1000 are reserved for system roles added by migrations.
        b.Property(r => r.Id).UseIdentityColumn(1000);
        b.Property(r => r.Name).HasMaxLength(100);
        b.Property(r => r.Description).HasMaxLength(300);
        b.HasIndex(r => r.Name).IsUnique();
        b.HasData(SystemRoles.All.Select(r => new
        {
            r.Id, r.Name, r.Description, IsSystem = true, IsActive = true, CreatedAt = SeededAt
        }));
    }
}

internal sealed class PermissionConfiguration : IEntityTypeConfiguration<Permission>
{
    public void Configure(EntityTypeBuilder<Permission> b)
    {
        b.Property(p => p.Id).ValueGeneratedNever();
        b.Property(p => p.Code).HasMaxLength(100);
        b.Property(p => p.Module).HasMaxLength(50);
        b.Property(p => p.Name).HasMaxLength(100);
        b.Property(p => p.Description).HasMaxLength(300);
        b.HasIndex(p => p.Code).IsUnique();
        b.HasData(Permissions.All.Select(p => new { p.Id, p.Code, p.Module, p.Name, p.Description }));
    }
}

internal sealed class UserRoleConfiguration : IEntityTypeConfiguration<UserRole>
{
    public void Configure(EntityTypeBuilder<UserRole> b)
    {
        b.HasKey(ur => new { ur.UserId, ur.RoleId });
        b.HasIndex(ur => ur.RoleId);
        b.HasOne(ur => ur.User).WithMany(u => u.UserRoles).HasForeignKey(ur => ur.UserId);
        b.HasOne(ur => ur.Role).WithMany(r => r.UserRoles).HasForeignKey(ur => ur.RoleId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
{
    public void Configure(EntityTypeBuilder<RolePermission> b)
    {
        b.HasKey(rp => new { rp.RoleId, rp.PermissionId });
        b.HasIndex(rp => rp.PermissionId);
        var ids = Permissions.All.ToDictionary(p => p.Code, p => p.Id);
        b.ToTable(t => t.HasCheckConstraint("CK_RolePermissions_SuperAdminOnly",
            $"[RoleId] = {SystemRoles.SuperAdminId} OR [PermissionId] NOT IN ({string.Join(", ", Permissions.SuperAdminOnly.Select(code => ids[code]))})"));
        b.HasData(SystemRoles.DefaultPermissions.SelectMany(
            role => role.Value.Select(code => new { RoleId = role.Key, PermissionId = ids[code] })));
    }
}

internal sealed class UserDutyConfiguration : IEntityTypeConfiguration<UserDuty>
{
    public void Configure(EntityTypeBuilder<UserDuty> b)
    {
        b.HasKey(d => new { d.UserId, d.Duty });
        b.HasOne(d => d.User).WithMany(u => u.Duties).HasForeignKey(d => d.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<User>().WithMany().HasForeignKey(d => d.AssignedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class UserSessionConfiguration : IEntityTypeConfiguration<UserSession>
{
    public void Configure(EntityTypeBuilder<UserSession> b)
    {
        b.Property(s => s.Id).ValueGeneratedNever();
        b.Property(s => s.RevokedReason).HasMaxLength(200);
        b.Property(s => s.IpAddress).HasMaxLength(45);
        b.Property(s => s.UserAgent).HasMaxLength(300);
        b.HasIndex(s => new { s.UserId, s.RevokedAt });
        b.HasIndex(s => s.ExpiresAt);
    }
}

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> b)
    {
        b.Property(t => t.TokenHash).HasMaxLength(64);
        b.HasIndex(t => t.TokenHash).IsUnique();
        b.HasIndex(t => t.SessionId);
    }
}

internal sealed class PasswordResetTokenConfiguration : IEntityTypeConfiguration<PasswordResetToken>
{
    public void Configure(EntityTypeBuilder<PasswordResetToken> b)
    {
        b.Property(t => t.TokenHash).HasMaxLength(64);
        b.HasIndex(t => t.TokenHash).IsUnique();
        b.HasIndex(t => t.UserId);
    }
}

internal sealed class MfaRecoveryCodeConfiguration : IEntityTypeConfiguration<MfaRecoveryCode>
{
    public void Configure(EntityTypeBuilder<MfaRecoveryCode> b)
    {
        b.Property(c => c.CodeHash).HasMaxLength(64);
        b.HasIndex(c => new { c.UserId, c.CodeHash }).IsUnique();
    }
}
