using GradeX.Application.Common;
using GradeX.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace GradeX.Infrastructure.Persistence;

public sealed class DatabaseInitializer(
    GradeXDbContext db, IPasswordService passwords, IConfiguration configuration, TimeProvider clock, ILogger<DatabaseInitializer> logger)
{
    public async Task RunAsync(CancellationToken ct = default)
    {
        if (configuration.GetValue<bool>("Database:MigrateOnStartup"))
        {
            logger.LogInformation("Applying database migrations");
            await db.Database.MigrateAsync(ct);
        }
        await CreateFirstSuperAdminAsync(ct);
    }

    /// <summary>Runs only while no Super Admin exists. The configured password must be changed at first sign-in.</summary>
    private async Task CreateFirstSuperAdminAsync(CancellationToken ct)
    {
        if (await db.UserRoles.AnyAsync(ur => ur.RoleId == SystemRoles.SuperAdminId, ct)) return;

        var section = configuration.GetSection("BootstrapAdmin");
        if (section["Username"] is not { Length: > 0 } username || section["Password"] is not { Length: > 0 } password
            || section["Email"] is not { Length: > 0 } email)
        {
            logger.LogWarning("No Super Admin exists. Set BootstrapAdmin:Username, Email and Password, then restart.");
            return;
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var admin = new User
        {
            Username = username, Email = email, FullName = section["FullName"] ?? "System Administrator",
            UserRoles = [new UserRole { RoleId = SystemRoles.SuperAdminId, AssignedAt = now }]
        };
        admin.SetPassword(passwords.Hash(password), mustChange: true, now);
        db.Users.Add(admin);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Created the first Super Admin account {Username}", username);
    }
}
