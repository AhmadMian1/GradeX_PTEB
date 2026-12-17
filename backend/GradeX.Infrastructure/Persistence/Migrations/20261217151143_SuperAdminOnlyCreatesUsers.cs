using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GradeX.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SuperAdminOnlyCreatesUsers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 3, 2 });

            // Custom roles may have been given the permission as well.
            migrationBuilder.Sql("DELETE FROM [RolePermissions] WHERE [PermissionId] = 3 AND [RoleId] <> 1;");

            migrationBuilder.AddCheckConstraint(
                name: "CK_RolePermissions_SuperAdminOnly",
                table: "RolePermissions",
                sql: "[RoleId] = 1 OR [PermissionId] NOT IN (3)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_RolePermissions_SuperAdminOnly",
                table: "RolePermissions");

            migrationBuilder.InsertData(
                table: "RolePermissions",
                columns: new[] { "PermissionId", "RoleId" },
                values: new object[] { 3, 2 });
        }
    }
}
