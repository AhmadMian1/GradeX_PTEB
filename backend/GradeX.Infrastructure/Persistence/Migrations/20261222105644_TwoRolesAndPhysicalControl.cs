using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace GradeX.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TwoRolesAndPhysicalControl : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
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

            // Two staff roles (user decision, 2026-12-22). Holders of the removed roles become Exam Admins with the duty
            // nearest to what they did; existing Exam Admins keep what they could do. A Super Admin adjusts it afterwards.
            migrationBuilder.Sql("""
                INSERT INTO [UserDuties] ([UserId], [Duty], [AssignedAt], [AssignedBy])
                SELECT DISTINCT ur.[UserId], d.[Duty], SYSUTCDATETIME(), NULL
                FROM [UserRoles] ur
                JOIN (VALUES (2, N'Papers'), (2, N'BookApproval'), (2, N'AiEvaluation'), (3, N'Scanning'), (4, N'PhysicalControl')) d([RoleId], [Duty]) ON d.[RoleId] = ur.[RoleId];
                INSERT INTO [UserRoles] ([UserId], [RoleId], [AssignedAt], [AssignedBy])
                SELECT DISTINCT ur.[UserId], 2, SYSUTCDATETIME(), NULL FROM [UserRoles] ur
                WHERE ur.[RoleId] IN (3, 4, 5) AND NOT EXISTS (SELECT 1 FROM [UserRoles] x WHERE x.[UserId] = ur.[UserId] AND x.[RoleId] = 2);
                DELETE FROM [UserRoles] WHERE [RoleId] IN (3, 4, 5);
                DELETE FROM [RolePermissions] WHERE [RoleId] IN (3, 4, 5) OR [PermissionId] IN (29, 30, 31);
                -- The Exam Admin role keeps looking only; papers, candidates and scanning come with duties.
                DELETE FROM [RolePermissions] WHERE [RoleId] = 2 AND [PermissionId] IN (16, 20, 23, 26, 32);
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_MarkSheets_Users_ExaminerId",
                table: "MarkSheets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_RolePermissions_SuperAdminOnly",
                table: "RolePermissions");

            migrationBuilder.DropIndex(
                name: "IX_MarkSheets_AnswerBookId",
                table: "MarkSheets");

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 29, 1 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 30, 1 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 31, 1 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 15, 2 });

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
                keyValues: new object[] { 21, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 22, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 24, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 25, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 27, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 28, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 29, 2 });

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
                keyValues: new object[] { 36, 2 });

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
                keyValues: new object[] { 1, 3 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 32, 3 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 33, 3 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 34, 3 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 1, 4 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 31, 4 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 40, 4 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 1, 5 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 14, 5 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 18, 5 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 20, 5 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 23, 5 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 24, 5 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 26, 5 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 27, 5 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 28, 5 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 29, 5 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 38, 5 });

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 29);

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 30);

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 31);

            migrationBuilder.DeleteData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 3);

            migrationBuilder.DeleteData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 4);

            migrationBuilder.DeleteData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 5);

            migrationBuilder.RenameColumn(
                name: "ExaminerId",
                table: "MarkSheets",
                newName: "ReviewerId");

            migrationBuilder.RenameIndex(
                name: "IX_MarkSheets_ExaminerId_Status",
                table: "MarkSheets",
                newName: "IX_MarkSheets_ReviewerId_Status");

            migrationBuilder.AddColumn<string>(
                name: "CheckProblems",
                table: "EvaluationRuns",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<DateTime>(
                name: "ChecksAcceptedAt",
                table: "EvaluationRuns",
                type: "datetime2(3)",
                precision: 3,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ChecksAcceptedBy",
                table: "EvaluationRuns",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChecksNote",
                table: "EvaluationRuns",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ChecksPassed",
                table: "EvaluationRuns",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.UpdateData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 38,
                column: "Description",
                value: "See AI recommendations, final marks and student reports.");

            migrationBuilder.UpdateData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 40,
                columns: new[] { "Description", "Name" },
                values: new object[] { "Check the AI's marks question by question, change a mark with a reason, and approve or reject the book. Never a book one scanned or evaluated.", "Physical Examination Control" });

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
                name: "IX_MarkSheets_AnswerBookId",
                table: "MarkSheets",
                column: "AnswerBookId",
                unique: true,
                filter: "[Status] <> 'Rejected'");

            migrationBuilder.AddCheckConstraint(
                name: "CK_MarkSheets_Rejected",
                table: "MarkSheets",
                sql: "[Status] <> 'Rejected' OR ([SubmittedAt] IS NOT NULL AND [Comment] IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_EvaluationRuns_ChecksAcceptedBy",
                table: "EvaluationRuns",
                column: "ChecksAcceptedBy");

            migrationBuilder.AddCheckConstraint(
                name: "CK_EvaluationRuns_ChecksAccepted",
                table: "EvaluationRuns",
                sql: "[ChecksAcceptedAt] IS NULL OR ([ChecksAcceptedBy] IS NOT NULL AND [ChecksNote] IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_UserDuties_AssignedBy",
                table: "UserDuties",
                column: "AssignedBy");

            migrationBuilder.AddForeignKey(
                name: "FK_EvaluationRuns_Users_ChecksAcceptedBy",
                table: "EvaluationRuns",
                column: "ChecksAcceptedBy",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MarkSheets_Users_ReviewerId",
                table: "MarkSheets",
                column: "ReviewerId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Runs marked before the checks existed count as passed.
            migrationBuilder.Sql("UPDATE [EvaluationRuns] SET [ChecksPassed] = 1 WHERE [Status] = 'Completed';");

            // A rejected check is a record too: neither it nor its marks may change.
            migrationBuilder.Sql("""
                EXEC(N'ALTER TRIGGER [dbo].[TR_ExaminerMarks_Locked] ON [dbo].[ExaminerMarks] AFTER INSERT, UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF NOT EXISTS (SELECT 1 FROM [dbo].[MarkSheets] s WHERE s.[Status] IN (''Submitted'', ''Rejected'')
                        AND (s.[Id] IN (SELECT [MarkSheetId] FROM inserted) OR s.[Id] IN (SELECT [MarkSheetId] FROM deleted))) RETURN;
                    THROW 51000, ''Approved or rejected marks cannot be changed.'', 1;
                END');
                """);
            migrationBuilder.Sql("""
                EXEC(N'ALTER TRIGGER [dbo].[TR_MarkSheets_Locked] ON [dbo].[MarkSheets] AFTER UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF NOT EXISTS (SELECT 1 FROM deleted WHERE [Status] IN (''Submitted'', ''Rejected'')) RETURN;
                    THROW 51000, ''Approved or rejected marks cannot be changed.'', 1;
                END');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("INSERT INTO [RolePermissions] ([RoleId], [PermissionId]) SELECT 2, p.[Id] FROM [Permissions] p WHERE p.[Id] IN (16, 20, 23, 26, 32) AND NOT EXISTS (SELECT 1 FROM [RolePermissions] x WHERE x.[RoleId] = 2 AND x.[PermissionId] = p.[Id]);");

            migrationBuilder.Sql("""
                EXEC(N'ALTER TRIGGER [dbo].[TR_ExaminerMarks_Locked] ON [dbo].[ExaminerMarks] AFTER INSERT, UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF NOT EXISTS (SELECT 1 FROM [dbo].[MarkSheets] s WHERE s.[Status] = ''Submitted''
                        AND (s.[Id] IN (SELECT [MarkSheetId] FROM inserted) OR s.[Id] IN (SELECT [MarkSheetId] FROM deleted))) RETURN;
                    THROW 51000, ''Submitted marks cannot be changed.'', 1;
                END');
                """);
            migrationBuilder.Sql("""
                EXEC(N'ALTER TRIGGER [dbo].[TR_MarkSheets_Locked] ON [dbo].[MarkSheets] AFTER UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF NOT EXISTS (SELECT 1 FROM deleted WHERE [Status] = ''Submitted'') RETURN;
                    THROW 51000, ''Submitted marks cannot be changed.'', 1;
                END');
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_EvaluationRuns_Users_ChecksAcceptedBy",
                table: "EvaluationRuns");

            migrationBuilder.DropForeignKey(
                name: "FK_MarkSheets_Users_ReviewerId",
                table: "MarkSheets");

            migrationBuilder.DropTable(
                name: "UserDuties");

            migrationBuilder.DropCheckConstraint(
                name: "CK_RolePermissions_SuperAdminOnly",
                table: "RolePermissions");

            migrationBuilder.DropIndex(
                name: "IX_MarkSheets_AnswerBookId",
                table: "MarkSheets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MarkSheets_Rejected",
                table: "MarkSheets");

            migrationBuilder.DropIndex(
                name: "IX_EvaluationRuns_ChecksAcceptedBy",
                table: "EvaluationRuns");

            migrationBuilder.DropCheckConstraint(
                name: "CK_EvaluationRuns_ChecksAccepted",
                table: "EvaluationRuns");

            migrationBuilder.DropColumn(
                name: "CheckProblems",
                table: "EvaluationRuns");

            migrationBuilder.DropColumn(
                name: "ChecksAcceptedAt",
                table: "EvaluationRuns");

            migrationBuilder.DropColumn(
                name: "ChecksAcceptedBy",
                table: "EvaluationRuns");

            migrationBuilder.DropColumn(
                name: "ChecksNote",
                table: "EvaluationRuns");

            migrationBuilder.DropColumn(
                name: "ChecksPassed",
                table: "EvaluationRuns");

            migrationBuilder.RenameColumn(
                name: "ReviewerId",
                table: "MarkSheets",
                newName: "ExaminerId");

            migrationBuilder.RenameIndex(
                name: "IX_MarkSheets_ReviewerId_Status",
                table: "MarkSheets",
                newName: "IX_MarkSheets_ExaminerId_Status");

            migrationBuilder.UpdateData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 38,
                column: "Description",
                value: "See AI recommendations, examiner marks and student reports.");

            migrationBuilder.UpdateData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 40,
                columns: new[] { "Description", "Name" },
                values: new object[] { "Confirm or change the marks of answer books allocated to oneself, and submit them.", "Mark answer books" });

            migrationBuilder.InsertData(
                table: "Permissions",
                columns: new[] { "Id", "Code", "Description", "Module", "Name" },
                values: new object[,]
                {
                    { 29, "Assignments.View", "See who marks which paper.", "Examiner assignment", "View examiner assignments" },
                    { 30, "Assignments.Manage", "Assign examiners and allocate answer books.", "Examiner assignment", "Assign examiners" },
                    { 31, "Assignments.ViewOwn", "See the papers assigned to oneself.", "Examiner assignment", "View own assignments" }
                });

            migrationBuilder.InsertData(
                table: "RolePermissions",
                columns: new[] { "PermissionId", "RoleId" },
                values: new object[,]
                {
                    { 15, 2 },
                    { 17, 2 },
                    { 19, 2 },
                    { 21, 2 },
                    { 22, 2 },
                    { 24, 2 },
                    { 25, 2 },
                    { 27, 2 },
                    { 28, 2 },
                    { 34, 2 },
                    { 35, 2 },
                    { 36, 2 },
                    { 37, 2 },
                    { 39, 2 }
                });

            migrationBuilder.UpdateData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 2,
                column: "Description",
                value: "Manages examinations, candidates and papers, and approves scanned answer books.");

            migrationBuilder.InsertData(
                table: "Roles",
                columns: new[] { "Id", "CreatedAt", "CreatedBy", "Description", "IsActive", "IsSystem", "Name", "UpdatedAt", "UpdatedBy" },
                values: new object[,]
                {
                    { 3, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "Scans answer books, checks what was read and settles warnings.", true, true, "Scanning Operator", null, null },
                    { 4, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "Evaluates assigned answers and awards marks.", true, true, "Examiner", null, null },
                    { 5, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "Approves marking rubrics, and reviews and moderates examiner marks.", true, true, "Head Examiner / Moderator", null, null }
                });

            migrationBuilder.InsertData(
                table: "RolePermissions",
                columns: new[] { "PermissionId", "RoleId" },
                values: new object[,]
                {
                    { 29, 1 },
                    { 30, 1 },
                    { 31, 1 },
                    { 29, 2 },
                    { 1, 3 },
                    { 32, 3 },
                    { 33, 3 },
                    { 34, 3 },
                    { 1, 4 },
                    { 31, 4 },
                    { 40, 4 },
                    { 1, 5 },
                    { 14, 5 },
                    { 18, 5 },
                    { 20, 5 },
                    { 23, 5 },
                    { 24, 5 },
                    { 26, 5 },
                    { 27, 5 },
                    { 28, 5 },
                    { 29, 5 },
                    { 38, 5 }
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_RolePermissions_SuperAdminOnly",
                table: "RolePermissions",
                sql: "[RoleId] = 1 OR [PermissionId] NOT IN (3, 30)");

            migrationBuilder.CreateIndex(
                name: "IX_MarkSheets_AnswerBookId",
                table: "MarkSheets",
                column: "AnswerBookId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_MarkSheets_Users_ExaminerId",
                table: "MarkSheets",
                column: "ExaminerId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
