using FluentValidation;
using GradeX.Application.Common;
using GradeX.Application.Security;
using GradeX.Domain.Auditing;
using GradeX.Domain.Identity;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Users;

/// <summary>The temporary password is returned once and stored only as a hash.</summary>
public sealed record TemporaryPasswordDto(int UserId, string Username, string TemporaryPassword);

public sealed record CreateUserCommand(string Username, string FullName, string Email, string? PhoneNumber, IReadOnlyList<int> RoleIds)
    : IRequest<TemporaryPasswordDto>;
public sealed record UpdateUserCommand(int Id, string FullName, string Email, string? PhoneNumber, byte[] RowVersion) : IRequest;
public sealed record SetUserStatusCommand(int Id, bool IsActive) : IRequest;
public sealed record SetUserRolesCommand(int Id, IReadOnlyList<int> RoleIds) : IRequest;
/// <summary>Replaces the duties of an Exam Admin. Only someone who may assign roles can do it.</summary>
public sealed record SetUserDutiesCommand(int Id, IReadOnlyList<Duty> Duties) : IRequest;
public sealed record ResetUserPasswordCommand(int Id) : IRequest<TemporaryPasswordDto>;
public sealed record ResetUserMfaCommand(int Id) : IRequest;
public sealed record UnlockUserCommand(int Id) : IRequest;

internal static class UserRules
{
    public static void FullName<T>(this IRuleBuilder<T, string> rule) => rule.NotEmpty().MaximumLength(150);
    public static void Email<T>(this IRuleBuilder<T, string> rule) => rule.NotEmpty().MaximumLength(256).EmailAddress();
    public static void Phone<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Matches(@"^(\+?[0-9][0-9 \-]{6,18})?$").WithMessage("Enter a valid phone number, for example +92 300 1234567.");
    public static string? NullIfBlank(this string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

internal sealed class CreateUserValidator : AbstractValidator<CreateUserCommand>
{
    public CreateUserValidator()
    {
        RuleFor(c => c.Username).NotEmpty().Length(3, 50).Matches("^[A-Za-z0-9._-]+$")
            .WithMessage("Use only letters, numbers, dots, hyphens and underscores.");
        RuleFor(c => c.FullName).FullName();
        RuleFor(c => c.Email).Email();
        RuleFor(c => c.PhoneNumber).Phone();
        RuleFor(c => c.RoleIds).NotNull();
    }
}
internal sealed class UpdateUserValidator : AbstractValidator<UpdateUserCommand>
{
    public UpdateUserValidator()
    {
        RuleFor(c => c.FullName).FullName();
        RuleFor(c => c.Email).Email();
        RuleFor(c => c.PhoneNumber).Phone();
        RuleFor(c => c.RowVersion).NotEmpty();
    }
}
internal sealed class SetUserRolesValidator : AbstractValidator<SetUserRolesCommand>
{
    public SetUserRolesValidator() => RuleFor(c => c.RoleIds).NotNull();
}
internal sealed class SetUserDutiesValidator : AbstractValidator<SetUserDutiesCommand>
{
    public SetUserDutiesValidator() { RuleFor(c => c.Duties).NotNull(); RuleForEach(c => c.Duties).IsInEnum(); }
}

/// <summary>Lookups and checks shared by the user commands.</summary>
public sealed class UserManagement(IApplicationDbContext db, ICurrentUser currentUser, PrivilegeGuard guard)
{
    public async Task<User> LoadManageableAsync(int id, CancellationToken ct)
    {
        var user = await db.Users.Include(u => u.UserRoles).ThenInclude(ur => ur.Role).FirstOrDefaultAsync(u => u.Id == id, ct)
            ?? throw new NotFoundException("User");
        await guard.EnsureCanManageUserAsync(id, ct);
        return user;
    }

    public void EnsureNotSelf(int id, string message)
    {
        if (id == currentUser.UserId) throw new BusinessRuleException(message);
    }

    public async Task EnsureNotLastSuperAdminAsync(User user, CancellationToken ct)
    {
        if (!user.IsActive || user.UserRoles.All(ur => ur.RoleId != SystemRoles.SuperAdminId)) return;
        var another = await db.Users.AnyAsync(
            u => u.Id != user.Id && u.IsActive && u.UserRoles.Any(ur => ur.RoleId == SystemRoles.SuperAdminId), ct);
        if (!another) throw new BusinessRuleException("This is the last active Super Admin. Assign another one first.");
    }

    public async Task<List<Role>> LoadRolesAsync(IEnumerable<int> roleIds, CancellationToken ct)
    {
        var ids = roleIds.Distinct().ToList();
        var roles = await db.Roles.Where(r => ids.Contains(r.Id)).ToListAsync(ct);
        if (roles.Count != ids.Count) throw new BusinessRuleException("One or more selected roles do not exist.");
        return roles;
    }

    public async Task EnsureEmailFreeAsync(string email, int? exceptId, CancellationToken ct)
    {
        if (await db.Users.AnyAsync(u => u.Email == email && u.Id != exceptId, ct))
            throw new ConflictException("Another account already uses this email address.");
    }
}

internal sealed class CreateUserHandler(
    IApplicationDbContext db, UserManagement users, PrivilegeGuard guard, IPasswordService passwords, AuditService audit,
    ICurrentUser currentUser, TimeProvider clock) : IRequestHandler<CreateUserCommand, TemporaryPasswordDto>
{
    public async Task<TemporaryPasswordDto> Handle(CreateUserCommand request, CancellationToken ct)
    {
        if (request.RoleIds.Count > 0 && !currentUser.Permissions.Contains(Permissions.UsersAssignRoles))
            throw new ForbiddenException("You can create users but not assign roles to them.");

        var email = request.Email.Trim();
        if (await db.Users.AnyAsync(u => u.Username == request.Username, ct))
            throw new ConflictException("This username is already taken.");
        await users.EnsureEmailFreeAsync(email, null, ct);
        var roles = await users.LoadRolesAsync(request.RoleIds, ct);
        if (roles.Any(r => !r.IsActive)) throw new BusinessRuleException("An inactive role cannot be assigned.");
        await guard.EnsureCanGrantRolesAsync([.. roles.Select(r => r.Id)], ct);

        var now = clock.GetUtcNow().UtcDateTime;
        var password = passwords.GenerateTemporary();
        var user = new User
        {
            Username = request.Username, FullName = request.FullName.Trim(), Email = email, PhoneNumber = request.PhoneNumber.NullIfBlank(),
            UserRoles = [.. roles.Select(r => new UserRole { RoleId = r.Id, AssignedAt = now, AssignedBy = currentUser.UserId })]
        };
        user.SetPassword(passwords.Hash(password), mustChange: true, now);
        db.Users.Add(user);

        // The audit row needs the generated user id, so both saves share one transaction.
        await db.InTransactionAsync(async () =>
        {
            await db.SaveChangesAsync(ct);
            audit.Add(AuditActions.UserCreated, $"Created user {user.Username}.", target: user,
                details: new { user.Username, user.FullName, user.Email, Roles = roles.Select(r => r.Name) });
            await db.SaveChangesAsync(ct);
        }, ct);
        return new TemporaryPasswordDto(user.Id, user.Username, password);
    }
}

internal sealed class UpdateUserHandler(IApplicationDbContext db, UserManagement users, AuditService audit) : IRequestHandler<UpdateUserCommand>
{
    public async Task Handle(UpdateUserCommand request, CancellationToken ct)
    {
        var user = await users.LoadManageableAsync(request.Id, ct);
        if (!user.RowVersion.SequenceEqual(request.RowVersion))
            throw new ConflictException("This user was changed by someone else. Reload and try again.");

        var email = request.Email.Trim();
        await users.EnsureEmailFreeAsync(email, user.Id, ct);
        var before = new { user.FullName, user.Email, user.PhoneNumber };
        user.FullName = request.FullName.Trim();
        user.Email = email;
        user.PhoneNumber = request.PhoneNumber.NullIfBlank();
        var after = new { user.FullName, user.Email, user.PhoneNumber };
        if (before.Equals(after)) return;

        audit.Add(AuditActions.UserUpdated, $"Updated user {user.Username}.", target: user, details: new { before, after });
        await db.SaveChangesAsync(ct);
    }
}

internal sealed class SetUserStatusHandler(IApplicationDbContext db, UserManagement users, CredentialService credentials, AuditService audit)
    : IRequestHandler<SetUserStatusCommand>
{
    public async Task Handle(SetUserStatusCommand request, CancellationToken ct)
    {
        users.EnsureNotSelf(request.Id, "You cannot change the status of your own account.");
        var user = await users.LoadManageableAsync(request.Id, ct);
        if (user.IsActive == request.IsActive) return;

        if (!request.IsActive)
        {
            await users.EnsureNotLastSuperAdminAsync(user, ct);
            await credentials.RevokeSessionsAsync(user.Id, "Account deactivated", null, ct);
            user.SecurityStamp = Guid.NewGuid();
        }
        user.IsActive = request.IsActive;
        audit.Add(request.IsActive ? AuditActions.UserActivated : AuditActions.UserDeactivated,
            $"{(request.IsActive ? "Activated" : "Deactivated")} user {user.Username}.", target: user);
        await db.SaveChangesAsync(ct);
    }
}

internal sealed class SetUserRolesHandler(
    IApplicationDbContext db, UserManagement users, PrivilegeGuard guard, AuditService audit, ICurrentUser currentUser, TimeProvider clock)
    : IRequestHandler<SetUserRolesCommand>
{
    public async Task Handle(SetUserRolesCommand request, CancellationToken ct)
    {
        users.EnsureNotSelf(request.Id, "You cannot change your own roles.");
        var user = await users.LoadManageableAsync(request.Id, ct);
        var roles = await users.LoadRolesAsync(request.RoleIds, ct);
        var current = user.UserRoles.Select(ur => ur.RoleId).ToHashSet();
        var added = roles.Where(r => !current.Contains(r.Id)).ToList();
        var removed = user.UserRoles.Where(ur => roles.All(r => r.Id != ur.RoleId)).ToList();
        if (added.Count == 0 && removed.Count == 0) return;

        if (added.Any(r => !r.IsActive)) throw new BusinessRuleException("An inactive role cannot be assigned.");
        await guard.EnsureCanGrantRolesAsync([.. added.Select(r => r.Id)], ct);
        if (removed.Any(ur => ur.RoleId == SystemRoles.SuperAdminId)) await users.EnsureNotLastSuperAdminAsync(user, ct);

        var before = user.UserRoles.Select(ur => ur.Role.Name).Order().ToList();
        var now = clock.GetUtcNow().UtcDateTime;
        foreach (var userRole in removed) user.UserRoles.Remove(userRole);
        // Duties belong to the Exam Admin role and go with it.
        if (removed.Any(ur => ur.RoleId == SystemRoles.ExamAdminId))
            db.UserDuties.RemoveRange(await db.UserDuties.Where(d => d.UserId == user.Id).ToListAsync(ct));
        foreach (var role in added)
            user.UserRoles.Add(new UserRole { RoleId = role.Id, AssignedAt = now, AssignedBy = currentUser.UserId });

        audit.Add(AuditActions.UserRolesChanged, $"Changed roles of {user.Username}.", target: user,
            details: new { before, after = roles.Select(r => r.Name).Order() });
        await db.SaveChangesAsync(ct);
    }
}

internal sealed class SetUserDutiesHandler(IApplicationDbContext db, UserManagement users, AuditService audit, ICurrentUser currentUser, TimeProvider clock)
    : IRequestHandler<SetUserDutiesCommand>
{
    public async Task Handle(SetUserDutiesCommand request, CancellationToken ct)
    {
        users.EnsureNotSelf(request.Id, "You cannot change your own duties.");
        var user = await users.LoadManageableAsync(request.Id, ct);
        var wanted = request.Duties.Distinct().Order().ToList();
        if (wanted.Count > 0 && user.UserRoles.All(ur => ur.RoleId != SystemRoles.ExamAdminId))
            throw new BusinessRuleException("Duties are given to Exam Admins. Give this account the Exam Admin role first.");
        var current = await db.UserDuties.Where(d => d.UserId == user.Id).ToListAsync(ct);
        var removed = current.Where(d => !wanted.Contains(d.Duty)).ToList();
        var added = wanted.Where(d => current.All(c => c.Duty != d)).ToList();
        if (removed.Count == 0 && added.Count == 0) return;

        var now = clock.GetUtcNow().UtcDateTime;
        db.UserDuties.RemoveRange(removed);
        foreach (var duty in added) db.UserDuties.Add(new UserDuty { UserId = user.Id, Duty = duty, AssignedAt = now, AssignedBy = currentUser.UserId });
        audit.Add(AuditActions.UserDutiesChanged, $"Changed the duties of {user.Username}.", target: user,
            details: new { before = current.Select(d => Duties.Of(d.Duty).Name).Order(), after = wanted.Select(d => Duties.Of(d).Name) });
        await db.SaveChangesAsync(ct);
    }
}

internal sealed class ResetUserPasswordHandler(
    IApplicationDbContext db, UserManagement users, IPasswordService passwords, CredentialService credentials, AuditService audit)
    : IRequestHandler<ResetUserPasswordCommand, TemporaryPasswordDto>
{
    public async Task<TemporaryPasswordDto> Handle(ResetUserPasswordCommand request, CancellationToken ct)
    {
        users.EnsureNotSelf(request.Id, "Use Change password on your account page for your own password.");
        var user = await users.LoadManageableAsync(request.Id, ct);
        var password = passwords.GenerateTemporary();
        await credentials.ReplacePasswordAsync(user, password, mustChange: true, "Password reset by administrator", null, ct);
        audit.Add(AuditActions.UserPasswordReset, $"Issued a temporary password to {user.Username}.", target: user);
        await db.SaveChangesAsync(ct);
        return new TemporaryPasswordDto(user.Id, user.Username, password);
    }
}

internal sealed class ResetUserMfaHandler(IApplicationDbContext db, UserManagement users, CredentialService credentials, AuditService audit)
    : IRequestHandler<ResetUserMfaCommand>
{
    public async Task Handle(ResetUserMfaCommand request, CancellationToken ct)
    {
        users.EnsureNotSelf(request.Id, "You cannot reset your own authenticator. Ask another administrator.");
        var user = await users.LoadManageableAsync(request.Id, ct);
        user.ClearMfa();
        db.MfaRecoveryCodes.RemoveRange(await db.MfaRecoveryCodes.Where(c => c.UserId == user.Id).ToListAsync(ct));
        await credentials.RevokeSessionsAsync(user.Id, "Authenticator reset by administrator", null, ct);
        audit.Add(AuditActions.UserMfaReset, $"Reset the authenticator of {user.Username}.", target: user);
        await db.SaveChangesAsync(ct);
    }
}

internal sealed class UnlockUserHandler(IApplicationDbContext db, UserManagement users, AuditService audit) : IRequestHandler<UnlockUserCommand>
{
    public async Task Handle(UnlockUserCommand request, CancellationToken ct)
    {
        var user = await users.LoadManageableAsync(request.Id, ct);
        if (user.LockoutEndAt is null && user.FailedLoginCount == 0) return;
        user.ClearLockout();
        audit.Add(AuditActions.UserUnlocked, $"Unlocked user {user.Username}.", target: user);
        await db.SaveChangesAsync(ct);
    }
}
