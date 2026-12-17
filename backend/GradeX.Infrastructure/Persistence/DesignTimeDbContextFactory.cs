using GradeX.Application.Common;
using GradeX.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace GradeX.Infrastructure.Persistence;

/// <summary>Lets "dotnet ef" create migrations without starting the API or needing its secrets.</summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<GradeXDbContext>
{
    public GradeXDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__GradeX")
            ?? "Server=localhost;Database=GradeX_DB;Trusted_Connection=True;TrustServerCertificate=True";
        var options = new DbContextOptionsBuilder<GradeXDbContext>().UseSqlServer(connection).Options;
        return new GradeXDbContext(options, new CurrentUser(), TimeProvider.System);
    }
}
