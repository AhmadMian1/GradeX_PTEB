using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace GradeX.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TwoUserModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "UserDuties");

            migrationBuilder.DropCheckConstraint(
                name: "CK_RolePermissions_SuperAdminOnly",
                table: "RolePermissions");

            migrationBuilder.AddColumn<int>(
                name: "DecidedBy",
                table: "MarkSheets",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MarkedBy",
                table: "ExaminerMarks",
                type: "int",
                nullable: true);

            migrationBuilder.UpdateData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 40,
                column: "Description",
                value: "Check the AI's marks question by question and change a mark with a reason.");

            migrationBuilder.InsertData(
                table: "Permissions",
                columns: new[] { "Id", "Code", "Description", "Module", "Name" },
                values: new object[] { 42, "Evaluations.Approve", "Approve the checked marks of a book, which makes them final, or send it back. Never a book one worked on or marked.", "Evaluation", "Approve final marks" });

            // Two-user model (user decision, 2026-12-26): every Exam Admin does all the work. A Super Admin may already
            // have ticked some of these on the role, so only the missing ones are added.
            migrationBuilder.Sql("INSERT INTO [RolePermissions] ([RoleId], [PermissionId]) SELECT 2, p.[Id] FROM [Permissions] p WHERE p.[Id] IN (15, 16, 17, 19, 20, 21, 23, 24, 26, 27, 32, 33, 34, 35, 37, 39, 40) AND NOT EXISTS (SELECT 1 FROM [RolePermissions] x WHERE x.[RoleId] = 2 AND x.[PermissionId] = p.[Id]);");
            // Approvals are the Super Admin's alone from now on.
            migrationBuilder.Sql("DELETE FROM [RolePermissions] WHERE [RoleId] <> 1 AND [PermissionId] IN (3, 22, 25, 28, 36, 42);");

            migrationBuilder.UpdateData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 2,
                column: "Description",
                value: "Does all examination work and checking: papers, answer keys, rubrics, scanning, AI evaluation and checking marks. A Super Admin approves.");

            migrationBuilder.InsertData(
                table: "RolePermissions",
                columns: new[] { "PermissionId", "RoleId" },
                values: new object[] { 42, 1 });

            migrationBuilder.AddCheckConstraint(
                name: "CK_RolePermissions_SuperAdminOnly",
                table: "RolePermissions",
                sql: "[RoleId] = 1 OR [PermissionId] NOT IN (3, 22, 25, 28, 36, 42)");

            migrationBuilder.CreateIndex(
                name: "IX_MarkSheets_DecidedBy",
                table: "MarkSheets",
                column: "DecidedBy");

            migrationBuilder.CreateIndex(
                name: "IX_ExaminerMarks_MarkedBy",
                table: "ExaminerMarks",
                column: "MarkedBy");

            migrationBuilder.AddForeignKey(
                name: "FK_ExaminerMarks_Users_MarkedBy",
                table: "ExaminerMarks",
                column: "MarkedBy",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MarkSheets_Users_DecidedBy",
                table: "MarkSheets",
                column: "DecidedBy",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Until now one reviewer gave every mark of a sheet and decided it. Recorded once, with the locks lifted only
            // for this; nothing else about decided marks changes.
            migrationBuilder.Sql("""
                DISABLE TRIGGER [dbo].[TR_MarkSheets_Locked] ON [dbo].[MarkSheets];
                DISABLE TRIGGER [dbo].[TR_ExaminerMarks_Locked] ON [dbo].[ExaminerMarks];
                UPDATE [MarkSheets] SET [DecidedBy] = [ReviewerId] WHERE [Status] IN ('Submitted', 'Rejected');
                UPDATE m SET m.[MarkedBy] = s.[ReviewerId] FROM [ExaminerMarks] m JOIN [MarkSheets] s ON s.[Id] = m.[MarkSheetId];
                ENABLE TRIGGER [dbo].[TR_ExaminerMarks_Locked] ON [dbo].[ExaminerMarks];
                ENABLE TRIGGER [dbo].[TR_MarkSheets_Locked] ON [dbo].[MarkSheets];
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ExaminerMarks_Users_MarkedBy",
                table: "ExaminerMarks");

            migrationBuilder.DropForeignKey(
                name: "FK_MarkSheets_Users_DecidedBy",
                table: "MarkSheets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_RolePermissions_SuperAdminOnly",
                table: "RolePermissions");

            migrationBuilder.DropIndex(
                name: "IX_MarkSheets_DecidedBy",
                table: "MarkSheets");

            migrationBuilder.DropIndex(
                name: "IX_ExaminerMarks_MarkedBy",
                table: "ExaminerMarks");

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 42, 1 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 15, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 16, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 17, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 19, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 20, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 21, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 23, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 24, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 26, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 27, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 32, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 33, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 34, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 35, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 37, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 39, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 40, 2 });

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 42);

            migrationBuilder.DropColumn(
                name: "DecidedBy",
                table: "MarkSheets");

            migrationBuilder.DropColumn(
                name: "MarkedBy",
                table: "ExaminerMarks");

            migrationBuilder.CreateTable(
                name: "UserDuties",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "int", nullable: false),
                    Duty = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    AssignedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    AssignedBy = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserDuties", x => new { x.UserId, x.Duty });
                    table.ForeignKey(
                        name: "FK_UserDuties_Users_AssignedBy",
                        column: x => x.AssignedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserDuties_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.UpdateData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 40,
                column: "Description",
                value: "Check the AI's marks question by question, change a mark with a reason, and approve or reject the book. Never a book one scanned or evaluated.");

            migrationBuilder.UpdateData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 2,
                column: "Description",
                value: "Runs examinations: papers, scanning, AI evaluation and Physical Examination Control, as far as the duties a Super Admin gives allow.");

            migrationBuilder.AddCheckConstraint(
                name: "CK_RolePermissions_SuperAdminOnly",
                table: "RolePermissions",
                sql: "[RoleId] = 1 OR [PermissionId] NOT IN (3)");

            migrationBuilder.CreateIndex(
                name: "IX_UserDuties_AssignedBy",
                table: "UserDuties",
                column: "AssignedBy");
        }
    }
}
