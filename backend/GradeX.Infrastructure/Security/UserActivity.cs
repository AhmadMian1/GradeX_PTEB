using GradeX.Application.Features.Users;
using GradeX.Domain.Auditing;
using GradeX.Domain.Identity;
using GradeX.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace GradeX.Infrastructure.Security;

/// <summary>
/// Looks for anything an account did: an audited action other than signing in, or a row in any table that names it.
/// The tables are found from the model, so a table added later is checked without changing this class.
/// </summary>
public sealed class UserActivity(GradeXDbContext db) : IUserActivity
{
    /// <summary>The account's own sign-in data, removed with it.</summary>
    private static readonly HashSet<Type> OwnData =
        [typeof(User), typeof(UserRole), typeof(UserPermission), typeof(UserSession), typeof(RefreshToken), typeof(PasswordResetToken), typeof(MfaRecoveryCode), typeof(AuditLog)];
    private static readonly string[] PeopleColumns = ["CreatedBy", "UpdatedBy"];

    public async Task<string?> FirstWorkAsync(int userId, CancellationToken ct)
    {
        var action = await db.AuditLogs.AsNoTracking().Where(a => a.ActorUserId == userId && !a.Action.StartsWith("Auth."))
            .OrderBy(a => a.Id).Select(a => a.Description).FirstOrDefaultAsync(ct);
        if (action is not null) return $"for example: {action.TrimEnd('.')}";

        foreach (var (table, column, label) in Columns())
        {
            // Table and column names come from the EF model, never from input; the user id is a parameter.
            var sql = "SELECT CASE WHEN EXISTS (SELECT 1 FROM " + table + " WHERE [" + column + "] = {0}) THEN 1 ELSE 0 END AS [Value]";
            var found = await db.Database.SqlQueryRaw<int>(sql, userId).SingleAsync(ct);
            if (found == 1) return $"recorded in {label}";
        }
        return null;
    }

    private IEnumerable<(string Table, string Column, string Label)> Columns()
    {
        foreach (var entity in db.Model.GetEntityTypes().Where(e => !OwnData.Contains(e.ClrType) && e.GetTableName() is not null && !e.IsOwned()))
        {
            var store = StoreObjectIdentifier.Table(entity.GetTableName()!, entity.GetSchema());
            var table = entity.GetSchema() is { } schema ? $"[{schema}].[{entity.GetTableName()}]" : $"[{entity.GetTableName()}]";
            var columns = entity.GetForeignKeys().Where(fk => fk.PrincipalEntityType.ClrType == typeof(User)).SelectMany(fk => fk.Properties)
                .Concat(entity.GetProperties().Where(p => PeopleColumns.Contains(p.Name)))
                .Select(p => p.GetColumnName(store)).OfType<string>().Distinct();
            foreach (var column in columns) yield return (table, column, entity.GetTableName()!);
        }
    }
}
