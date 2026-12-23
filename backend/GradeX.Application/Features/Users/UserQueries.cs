using FluentValidation;
using GradeX.Application.Common;
using GradeX.Application.Features.Audit;
using GradeX.Domain.Identity;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Users;

public sealed record RoleRefDto(int Id, string Name);

public sealed record UserListItemDto(
    int Id, string Username, string FullName, string Email, bool IsActive, bool IsLocked, bool MfaEnabled,
    DateTime? LastLoginAt, IReadOnlyList<RoleRefDto> Roles);

public sealed record UserDetailDto(
    int Id, string Username, string FullName, string Email, string? PhoneNumber, bool IsActive, bool IsLocked, bool MfaEnabled,
    bool MustChangePassword, DateTime? LastLoginAt, DateTime CreatedAt, string? CreatedByName, DateTime? UpdatedAt, string? UpdatedByName,
    IReadOnlyList<RoleRefDto> Roles, IReadOnlyList<Duty> Duties, byte[] RowVersion);

/// <summary>A duty a Super Admin can give an Exam Admin, with the permissions it brings.</summary>
public sealed record DutyDto(Duty Duty, string Name, string Description, IReadOnlyList<string> Permissions);
public sealed record GetDutiesQuery : IRequest<IReadOnlyList<DutyDto>>;

public enum UserStatusFilter { Active, Inactive, Locked }

public sealed record GetUsersQuery(
    string? Search = null, int? RoleId = null, UserStatusFilter? Status = null,
    string SortBy = "fullName", bool Descending = false, int Page = 1, int PageSize = 10)
    : IRequest<PagedResult<UserListItemDto>>, IPagedQuery;

public sealed record GetUserQuery(int Id) : IRequest<UserDetailDto>;

public sealed record GetUserActivityQuery(int UserId, int Page = 1, int PageSize = 10) : IRequest<PagedResult<AuditLogDto>>, IPagedQuery;

internal sealed class GetUsersValidator : AbstractValidator<GetUsersQuery>
{
    private static readonly string[] SortFields = ["fullName", "username", "email", "lastLoginAt", "createdAt"];

    public GetUsersValidator()
    {
        this.AddPagingRules();
        RuleFor(q => q.Search).MaximumLength(100);
        RuleFor(q => q.Status).IsInEnum();
        RuleFor(q => q.SortBy).Must(s => SortFields.Contains(s)).WithMessage($"Sort by one of: {string.Join(", ", SortFields)}.");
    }
}
internal sealed class GetUserActivityValidator : AbstractValidator<GetUserActivityQuery>
{
    public GetUserActivityValidator() => this.AddPagingRules();
}

internal sealed class GetUsersHandler(IApplicationDbContext db, TimeProvider clock) : IRequestHandler<GetUsersQuery, PagedResult<UserListItemDto>>
{
    public Task<PagedResult<UserListItemDto>> Handle(GetUsersQuery q, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var users = db.Users.AsNoTracking();

        if (q.Search?.Trim() is { Length: > 0 } search)
            users = users.Where(u => u.FullName.Contains(search) || u.Username.Contains(search) || u.Email.Contains(search));
        if (q.RoleId is { } roleId)
            users = users.Where(u => u.UserRoles.Any(ur => ur.RoleId == roleId));
        users = q.Status switch
        {
            UserStatusFilter.Active => users.Where(u => u.IsActive),
            UserStatusFilter.Inactive => users.Where(u => !u.IsActive),
            UserStatusFilter.Locked => users.Where(u => u.LockoutEndAt > now),
            _ => users
        };

        var ordered = (q.SortBy, q.Descending) switch
        {
            ("username", false) => users.OrderBy(u => u.Username),
            ("username", true) => users.OrderByDescending(u => u.Username),
            ("email", false) => users.OrderBy(u => u.Email),
            ("email", true) => users.OrderByDescending(u => u.Email),
            ("lastLoginAt", false) => users.OrderBy(u => u.LastLoginAt),
            ("lastLoginAt", true) => users.OrderByDescending(u => u.LastLoginAt),
            ("createdAt", false) => users.OrderBy(u => u.CreatedAt),
            ("createdAt", true) => users.OrderByDescending(u => u.CreatedAt),
            (_, true) => users.OrderByDescending(u => u.FullName),
            _ => users.OrderBy(u => u.FullName)
        };

        return ordered.ThenBy(u => u.Id).Select(u => new UserListItemDto(
            u.Id, u.Username, u.FullName, u.Email, u.IsActive, u.LockoutEndAt != null && u.LockoutEndAt > now, u.MfaEnabled, u.LastLoginAt,
            u.UserRoles.OrderBy(ur => ur.RoleId).Select(ur => new RoleRefDto(ur.RoleId, ur.Role.Name)).ToList()))
            .ToPagedResultAsync(q, ct);
    }
}

internal sealed class GetUserHandler(IApplicationDbContext db, TimeProvider clock) : IRequestHandler<GetUserQuery, UserDetailDto>
{
    public async Task<UserDetailDto> Handle(GetUserQuery request, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var user = await db.Users.AsNoTracking().Where(u => u.Id == request.Id).Select(u => new UserDetailDto(
            u.Id, u.Username, u.FullName, u.Email, u.PhoneNumber, u.IsActive, u.LockoutEndAt != null && u.LockoutEndAt > now, u.MfaEnabled,
            u.MustChangePassword, u.LastLoginAt, u.CreatedAt,
            db.Users.Where(c => c.Id == u.CreatedBy).Select(c => c.FullName).FirstOrDefault(), u.UpdatedAt,
            db.Users.Where(c => c.Id == u.UpdatedBy).Select(c => c.FullName).FirstOrDefault(),
            u.UserRoles.OrderBy(ur => ur.RoleId).Select(ur => new RoleRefDto(ur.RoleId, ur.Role.Name)).ToList(),
            u.Duties.Select(d => d.Duty).ToList(), u.RowVersion))
            .FirstOrDefaultAsync(ct) ?? throw new NotFoundException("User");
        // In the order the duties follow the work, not alphabetically as stored.
        return user with { Duties = [.. user.Duties.Order()] };
    }
}

internal sealed class GetDutiesHandler : IRequestHandler<GetDutiesQuery, IReadOnlyList<DutyDto>>
{
    public Task<IReadOnlyList<DutyDto>> Handle(GetDutiesQuery q, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<DutyDto>>([.. Duties.All.Select(d => new DutyDto(d.Duty, d.Name, d.Description, d.Permissions))]);
}

internal sealed class GetUserActivityHandler(IApplicationDbContext db) : IRequestHandler<GetUserActivityQuery, PagedResult<AuditLogDto>>
{
    public Task<PagedResult<AuditLogDto>> Handle(GetUserActivityQuery q, CancellationToken ct) =>
        db.AuditLogs.AsNoTracking()
            .Where(a => a.ActorUserId == q.UserId || a.TargetUserId == q.UserId)
            .OrderByDescending(a => a.Id).SelectDto(db).ToPagedResultAsync(q, ct);
}
