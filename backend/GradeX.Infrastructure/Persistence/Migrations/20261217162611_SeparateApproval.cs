using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace GradeX.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SeparateApproval : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_PaperVersion_Draft",
                table: "PaperVersions");

            migrationBuilder.DropIndex(
                name: "UX_MarkingRubric_Draft",
                table: "MarkingRubrics");

            migrationBuilder.DropIndex(
                name: "UX_AnswerKey_Draft",
                table: "AnswerKeys");

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 2, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 4, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 5, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 6, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 7, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 9, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 10, 2 });

            migrationBuilder.AddColumn<DateTime>(
                name: "SubmittedAt",
                table: "PaperVersions",
                type: "datetime2(3)",
                precision: 3,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SubmittedBy",
                table: "PaperVersions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SubmittedAt",
                table: "MarkingRubrics",
                type: "datetime2(3)",
                precision: 3,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SubmittedBy",
                table: "MarkingRubrics",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SubmittedAt",
                table: "AnswerKeys",
                type: "datetime2(3)",
                precision: 3,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SubmittedBy",
                table: "AnswerKeys",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DocumentEvents",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PaperVersionId = table.Column<int>(type: "int", nullable: true),
                    AnswerKeyId = table.Column<int>(type: "int", nullable: true),
                    MarkingRubricId = table.Column<int>(type: "int", nullable: true),
                    Type = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    OccurredAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Comment = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentEvents", x => x.Id);
                    table.CheckConstraint("CK_DocumentEvents_OneDocument", "(CASE WHEN [PaperVersionId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [AnswerKeyId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [MarkingRubricId] IS NULL THEN 0 ELSE 1 END) = 1");
                    table.ForeignKey(
                        name: "FK_DocumentEvents_AnswerKeys_AnswerKeyId",
                        column: x => x.AnswerKeyId,
                        principalTable: "AnswerKeys",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentEvents_MarkingRubrics_MarkingRubricId",
                        column: x => x.MarkingRubricId,
                        principalTable: "MarkingRubrics",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentEvents_PaperVersions_PaperVersionId",
                        column: x => x.PaperVersionId,
                        principalTable: "PaperVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentEvents_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.UpdateData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 1,
                column: "Description",
                value: "Manages users, roles and system configuration, with access to every module.");

            migrationBuilder.UpdateData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 2,
                column: "Description",
                value: "Manages examinations, candidates, papers and examiner assignments.");

            migrationBuilder.CreateIndex(
                name: "UX_PaperVersion_Draft",
                table: "PaperVersions",
                column: "PaperId",
                unique: true,
                filter: "[Status] IN ('Draft', 'Submitted')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PaperVersion_SeparateApproval",
                table: "PaperVersions",
                sql: "[ApprovedBy] IS NULL OR [SubmittedBy] IS NULL OR [ApprovedBy] <> [SubmittedBy]");

            migrationBuilder.CreateIndex(
                name: "UX_MarkingRubric_Draft",
                table: "MarkingRubrics",
                column: "PaperVersionId",
                unique: true,
                filter: "[Status] IN ('Draft', 'Submitted')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_MarkingRubric_SeparateApproval",
                table: "MarkingRubrics",
                sql: "[ApprovedBy] IS NULL OR [SubmittedBy] IS NULL OR [ApprovedBy] <> [SubmittedBy]");

            migrationBuilder.CreateIndex(
                name: "UX_AnswerKey_Draft",
                table: "AnswerKeys",
                column: "PaperVersionId",
                unique: true,
                filter: "[Status] IN ('Draft', 'Submitted')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_AnswerKey_SeparateApproval",
                table: "AnswerKeys",
                sql: "[ApprovedBy] IS NULL OR [SubmittedBy] IS NULL OR [ApprovedBy] <> [SubmittedBy]");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentEvents_AnswerKeyId",
                table: "DocumentEvents",
                column: "AnswerKeyId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentEvents_MarkingRubricId",
                table: "DocumentEvents",
                column: "MarkingRubricId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentEvents_PaperVersionId",
                table: "DocumentEvents",
                column: "PaperVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentEvents_UserId",
                table: "DocumentEvents",
                column: "UserId");

            // Existing versions get their history from the audit log, so the people who worked on them cannot approve them either.
            // EXEC, because the idempotent script compiles each batch before the table exists.
            migrationBuilder.Sql("""
                EXEC(N'INSERT INTO [DocumentEvents] ([PaperVersionId], [Type], [UserId], [OccurredAt], [Description])
                SELECT x.[Id], x.[Type], x.[UserId], x.[At], x.[Description] FROM (
                    SELECT d.[Id], N''Created'' AS [Type], d.[CreatedBy] AS [UserId], d.[CreatedAt] AS [At], N''Created'' AS [Description], 1 AS [Step] FROM [PaperVersions] d
                    UNION ALL
                    SELECT d.[Id], N''Edited'', a.[ActorUserId], a.[OccurredAt], a.[Description], 2 FROM [PaperVersions] d
                    JOIN [AuditLogs] a ON a.[EntityType] = N''PaperVersion'' AND a.[EntityId] = CONVERT(nvarchar(60), d.[Id]) AND a.[Action] IN (''Paper.VersionUpdated'', ''Paper.StructureChanged'')
                    UNION ALL
                    SELECT d.[Id], N''Approved'', d.[ApprovedBy], d.[ApprovedAt], N''Approved'', 3 FROM [PaperVersions] d
                ) x WHERE x.[UserId] IS NOT NULL AND x.[At] IS NOT NULL ORDER BY x.[At], x.[Step];
                INSERT INTO [DocumentEvents] ([AnswerKeyId], [Type], [UserId], [OccurredAt], [Description])
                SELECT x.[Id], x.[Type], x.[UserId], x.[At], x.[Description] FROM (
                    SELECT d.[Id], N''Created'' AS [Type], d.[CreatedBy] AS [UserId], d.[CreatedAt] AS [At], N''Created'' AS [Description], 1 AS [Step] FROM [AnswerKeys] d
                    UNION ALL
                    SELECT d.[Id], N''Edited'', a.[ActorUserId], a.[OccurredAt], a.[Description], 2 FROM [AnswerKeys] d
                    JOIN [AuditLogs] a ON a.[EntityType] = N''AnswerKey'' AND a.[EntityId] = CONVERT(nvarchar(60), d.[Id]) AND a.[Action] IN (''AnswerKey.Updated'')
                    UNION ALL
                    SELECT d.[Id], N''Approved'', d.[ApprovedBy], d.[ApprovedAt], N''Approved'', 3 FROM [AnswerKeys] d
                ) x WHERE x.[UserId] IS NOT NULL AND x.[At] IS NOT NULL ORDER BY x.[At], x.[Step];
                INSERT INTO [DocumentEvents] ([MarkingRubricId], [Type], [UserId], [OccurredAt], [Description])
                SELECT x.[Id], x.[Type], x.[UserId], x.[At], x.[Description] FROM (
                    SELECT d.[Id], N''Created'' AS [Type], d.[CreatedBy] AS [UserId], d.[CreatedAt] AS [At], N''Created'' AS [Description], 1 AS [Step] FROM [MarkingRubrics] d
                    UNION ALL
                    SELECT d.[Id], N''Edited'', a.[ActorUserId], a.[OccurredAt], a.[Description], 2 FROM [MarkingRubrics] d
                    JOIN [AuditLogs] a ON a.[EntityType] = N''MarkingRubric'' AND a.[EntityId] = CONVERT(nvarchar(60), d.[Id]) AND a.[Action] IN (''Rubric.Updated'')
                    UNION ALL
                    SELECT d.[Id], N''Approved'', d.[ApprovedBy], d.[ApprovedAt], N''Approved'', 3 FROM [MarkingRubrics] d
                ) x WHERE x.[UserId] IS NOT NULL AND x.[At] IS NOT NULL ORDER BY x.[At], x.[Step];');
                """);

            migrationBuilder.Sql("""
                EXEC(N'CREATE TRIGGER [dbo].[TR_DocumentEvents_Immutable] ON [dbo].[DocumentEvents] AFTER UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
                    THROW 51000, ''Approval history cannot be changed or deleted.'', 1;
                END');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DocumentEvents");

            migrationBuilder.DropIndex(
                name: "UX_PaperVersion_Draft",
                table: "PaperVersions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PaperVersion_SeparateApproval",
                table: "PaperVersions");

            migrationBuilder.DropIndex(
                name: "UX_MarkingRubric_Draft",
                table: "MarkingRubrics");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MarkingRubric_SeparateApproval",
                table: "MarkingRubrics");

            migrationBuilder.DropIndex(
                name: "UX_AnswerKey_Draft",
                table: "AnswerKeys");

            migrationBuilder.DropCheckConstraint(
                name: "CK_AnswerKey_SeparateApproval",
                table: "AnswerKeys");

            migrationBuilder.DropColumn(
                name: "SubmittedAt",
                table: "PaperVersions");

            migrationBuilder.DropColumn(
                name: "SubmittedBy",
                table: "PaperVersions");

            migrationBuilder.DropColumn(
                name: "SubmittedAt",
                table: "MarkingRubrics");

            migrationBuilder.DropColumn(
                name: "SubmittedBy",
                table: "MarkingRubrics");

            migrationBuilder.DropColumn(
                name: "SubmittedAt",
                table: "AnswerKeys");

            migrationBuilder.DropColumn(
                name: "SubmittedBy",
                table: "AnswerKeys");

            migrationBuilder.InsertData(
                table: "RolePermissions",
                columns: new[] { "PermissionId", "RoleId" },
                values: new object[,]
                {
                    { 2, 2 },
                    { 4, 2 },
                    { 5, 2 },
                    { 6, 2 },
                    { 7, 2 },
                    { 9, 2 },
                    { 10, 2 }
                });

            migrationBuilder.UpdateData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 1,
                column: "Description",
                value: "Full control of the system, including security settings.");

            migrationBuilder.UpdateData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 2,
                column: "Description",
                value: "Manages examinations and staff accounts.");

            migrationBuilder.CreateIndex(
                name: "UX_PaperVersion_Draft",
                table: "PaperVersions",
                column: "PaperId",
                unique: true,
                filter: "[Status] = 'Draft'");

            migrationBuilder.CreateIndex(
                name: "UX_MarkingRubric_Draft",
                table: "MarkingRubrics",
                column: "PaperVersionId",
                unique: true,
                filter: "[Status] = 'Draft'");

            migrationBuilder.CreateIndex(
                name: "UX_AnswerKey_Draft",
                table: "AnswerKeys",
                column: "PaperVersionId",
                unique: true,
                filter: "[Status] = 'Draft'");
        }
    }
}
