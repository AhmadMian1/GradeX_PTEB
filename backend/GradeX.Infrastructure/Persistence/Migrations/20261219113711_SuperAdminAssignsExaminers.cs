using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GradeX.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SuperAdminAssignsExaminers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_RolePermissions_SuperAdminOnly",
                table: "RolePermissions");

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 30, 2 });

            // Custom roles may have been given the permission as well.
            migrationBuilder.Sql("DELETE FROM [RolePermissions] WHERE [PermissionId] = 30 AND [RoleId] <> 1;");

            migrationBuilder.UpdateData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 2,
                column: "Description",
                value: "Manages examinations, candidates and papers, and approves scanned answer books.");

            migrationBuilder.AddCheckConstraint(
                name: "CK_RolePermissions_SuperAdminOnly",
                table: "RolePermissions",
                sql: "[RoleId] = 1 OR [PermissionId] NOT IN (3, 30)");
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
                values: new object[] { 30, 2 });

            migrationBuilder.UpdateData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 2,
                column: "Description",
                value: "Manages examinations, candidates, papers and examiner assignments, and approves scanned answer books.");

            migrationBuilder.AddCheckConstraint(
                name: "CK_RolePermissions_SuperAdminOnly",
                table: "RolePermissions",
                sql: "[RoleId] = 1 OR [PermissionId] NOT IN (3)");
        }
    }
}
