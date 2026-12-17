using FluentValidation;
using GradeX.Application.Common;
using GradeX.Domain.Auditing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Features.Audit;

public sealed record AuditLogDto(
    long Id, DateTime OccurredAt, string Action, bool Succeeded, string? ActorName, string? TargetName,
    string? EntityType, string? EntityId, string Description, string? Details, string? IpAddress, string? UserAgent);

/// <param name="From">Inclusive.</param>
/// <param name="To">Exclusive.</param>
public sealed record GetAuditLogsQuery(
    string? Search = null, string? Action = null, bool? Succeeded = null, DateTimeOffset? From = null, DateTimeOffset? To = null,
    int Page = 1, int PageSize = 25) : IRequest<PagedResult<AuditLogDto>>, IPagedQuery;

internal sealed class GetAuditLogsValidator : AbstractValidator<GetAuditLogsQuery>
{
    public GetAuditLogsValidator()
    {
        this.AddPagingRules();
        RuleFor(q => q.Search).MaximumLength(100);
        RuleFor(q => q.Action).Must(a => a is null || AuditActions.All.Contains(a)).WithMessage("Unknown audit action.");
        RuleFor(q => q.To).Must((q, to) => q.From is null || to is null || to > q.From)
            .WithMessage("The end date must be after the start date.");
    }
}

internal sealed class GetAuditLogsHandler(IApplicationDbContext db) : IRequestHandler<GetAuditLogsQuery, PagedResult<AuditLogDto>>
{
    public Task<PagedResult<AuditLogDto>> Handle(GetAuditLogsQuery q, CancellationToken ct)
    {
        var logs = db.AuditLogs.AsNoTracking();
        if (q.Search?.Trim() is { Length: > 0 } search)
            logs = logs.Where(a => a.ActorName!.Contains(search) || a.Description.Contains(search) || a.IpAddress!.Contains(search));
        if (q.Action is not null) logs = logs.Where(a => a.Action == q.Action);
        if (q.Succeeded is { } ok) logs = logs.Where(a => a.Succeeded == ok);
        if (q.From?.UtcDateTime is { } from) logs = logs.Where(a => a.OccurredAt >= from);
        if (q.To?.UtcDateTime is { } to) logs = logs.Where(a => a.OccurredAt < to);
        return logs.OrderByDescending(a => a.Id).SelectDto(db).ToPagedResultAsync(q, ct);
    }
}

internal static class AuditLogProjection
{
    public static IQueryable<AuditLogDto> SelectDto(this IQueryable<AuditLog> logs, IApplicationDbContext db) =>
        logs.Select(a => new AuditLogDto(
            a.Id, a.OccurredAt, a.Action, a.Succeeded, a.ActorName,
            db.Users.Where(u => u.Id == a.TargetUserId).Select(u => u.Username).FirstOrDefault(),
            a.EntityType, a.EntityId, a.Description, a.Details, a.IpAddress, a.UserAgent));
}
