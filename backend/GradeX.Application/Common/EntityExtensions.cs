using FluentValidation;
using GradeX.Application.Security;
using GradeX.Domain.Academics;
using GradeX.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace GradeX.Application.Common;

public sealed record OptionDto(int Id, string Name);

public static class EntityExtensions
{
    /// <summary>Rejects an edit based on data that someone else has changed since it was loaded.</summary>
    public static void EnsureUnchanged(this AuditableEntity entity, byte[]? rowVersion)
    {
        if (rowVersion is null || !entity.RowVersion.SequenceEqual(rowVersion))
            throw new ConflictException("This record was changed by someone else. Reload and try again.");
    }

    /// <summary>Saves a new record and its audit row together. The audit row needs the generated id.</summary>
    public static Task SaveNewAsync(this IApplicationDbContext db, AuditService audit, AuditableEntity entity,
        string action, string description, object? details, CancellationToken ct) => db.InTransactionAsync(async () =>
        {
            await db.SaveChangesAsync(ct);
            audit.AddFor(entity, action, description, details);
            await db.SaveChangesAsync(ct);
        }, ct);

    public static void AddFor(this AuditService audit, AuditableEntity entity, string action, string description, object? details = null) =>
        audit.Add(action, description, entityType: entity.GetType().Name, entityId: entity.Id.ToString(), details: details);

    public static async Task<Examination> LoadExaminationAsync(this IApplicationDbContext db, int id, CancellationToken ct) =>
        await db.Examinations.FirstOrDefaultAsync(e => e.Id == id, ct) ?? throw new NotFoundException("Examination");

    public static void EnsurePlanning(this Examination examination)
    {
        if (!examination.IsPlanning)
            throw new BusinessRuleException("This can be changed only while the examination is a draft or scheduled.");
    }

    public static void EnsureNotFinished(this Examination examination)
    {
        if (examination.IsFinished) throw new BusinessRuleException("This examination is closed, so its records can no longer be changed.");
    }
}

internal static class RuleExtensions
{
    public static void Code<T>(this IRuleBuilder<T, string> rule, int maximum = 20) => rule.NotEmpty().MaximumLength(maximum)
        .Matches(@"^[A-Za-z0-9][A-Za-z0-9 ./_-]*$").WithMessage("Use letters, numbers, spaces and . / _ - only.");

    public static void Marks<T>(this IRuleBuilder<T, decimal> rule) => rule.GreaterThan(0).LessThanOrEqualTo(1000)
        .PrecisionScale(6, 2, true).WithMessage("Use at most two decimal places.");

    /// <summary>Trims entries and drops blank ones.</summary>
    public static List<string> Clean(this IEnumerable<string>? values) =>
        [.. (values ?? []).Select(v => v.Trim()).Where(v => v.Length > 0)];
}
