using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace GradeX.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AnswerEvaluation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BarcodePageNumber",
                table: "AnswerBookPages",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BarcodeStatus",
                table: "AnswerBookPages",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "NotChecked");

            migrationBuilder.AddColumn<string>(
                name: "BarcodeValue",
                table: "AnswerBookPages",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "EvaluationRuns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AnswerBookId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    PaperVersionId = table.Column<int>(type: "int", nullable: false),
                    AnswerKeyId = table.Column<int>(type: "int", nullable: true),
                    RubricId = table.Column<int>(type: "int", nullable: true),
                    Engine = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Error = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    InputTokens = table.Column<long>(type: "bigint", nullable: false),
                    OutputTokens = table.Column<long>(type: "bigint", nullable: false),
                    PagesSent = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    PagesWithheld = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Unmatched = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RequestedBy = table.Column<int>(type: "int", nullable: true),
                    RequestedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    StartedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EvaluationRuns", x => x.Id);
                    table.CheckConstraint("CK_EvaluationRuns_Completed", "[Status] <> 'Completed' OR ([CompletedAt] IS NOT NULL AND [AnswerKeyId] IS NOT NULL AND [RubricId] IS NOT NULL AND [Engine] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_EvaluationRuns_AnswerBooks_AnswerBookId",
                        column: x => x.AnswerBookId,
                        principalTable: "AnswerBooks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EvaluationRuns_AnswerKeys_AnswerKeyId",
                        column: x => x.AnswerKeyId,
                        principalTable: "AnswerKeys",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EvaluationRuns_MarkingRubrics_RubricId",
                        column: x => x.RubricId,
                        principalTable: "MarkingRubrics",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EvaluationRuns_PaperVersions_PaperVersionId",
                        column: x => x.PaperVersionId,
                        principalTable: "PaperVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EvaluationRuns_Users_RequestedBy",
                        column: x => x.RequestedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MarkSheets",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AnswerBookId = table.Column<int>(type: "int", nullable: false),
                    ExaminerId = table.Column<int>(type: "int", nullable: false),
                    PaperVersionId = table.Column<int>(type: "int", nullable: false),
                    RubricId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    TotalMarks = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: true),
                    MaximumMarks = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    Comment = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    SubmittedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    MarksUpdatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    CreatedBy = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    UpdatedBy = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MarkSheets", x => x.Id);
                    table.CheckConstraint("CK_MarkSheets_Submitted", "[Status] <> 'Submitted' OR ([SubmittedAt] IS NOT NULL AND [TotalMarks] IS NOT NULL AND [TotalMarks] >= 0 AND [TotalMarks] <= [MaximumMarks])");
                    table.ForeignKey(
                        name: "FK_MarkSheets_AnswerBooks_AnswerBookId",
                        column: x => x.AnswerBookId,
                        principalTable: "AnswerBooks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MarkSheets_MarkingRubrics_RubricId",
                        column: x => x.RubricId,
                        principalTable: "MarkingRubrics",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MarkSheets_PaperVersions_PaperVersionId",
                        column: x => x.PaperVersionId,
                        principalTable: "PaperVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MarkSheets_Users_ExaminerId",
                        column: x => x.ExaminerId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MarkRecommendations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RunId = table.Column<int>(type: "int", nullable: false),
                    QuestionId = table.Column<int>(type: "int", nullable: false),
                    IsAnswered = table.Column<bool>(type: "bit", nullable: false),
                    Pages = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Transcript = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RecommendedMarks = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    MaximumMarks = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    ReadingConfidence = table.Column<decimal>(type: "decimal(4,3)", precision: 4, scale: 3, nullable: false),
                    MappingConfidence = table.Column<decimal>(type: "decimal(4,3)", precision: 4, scale: 3, nullable: false),
                    MarkingConfidence = table.Column<decimal>(type: "decimal(4,3)", precision: 4, scale: 3, nullable: false),
                    Criteria = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Reasoning = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Feedback = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NeedsReview = table.Column<bool>(type: "bit", nullable: false),
                    ReviewReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MarkRecommendations", x => x.Id);
                    table.CheckConstraint("CK_MarkRecommendations_Marks", "[RecommendedMarks] >= 0 AND [RecommendedMarks] <= [MaximumMarks]");
                    table.CheckConstraint("CK_MarkRecommendations_Unanswered", "[IsAnswered] = 1 OR [RecommendedMarks] = 0");
                    table.ForeignKey(
                        name: "FK_MarkRecommendations_EvaluationRuns_RunId",
                        column: x => x.RunId,
                        principalTable: "EvaluationRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MarkRecommendations_Questions_QuestionId",
                        column: x => x.QuestionId,
                        principalTable: "Questions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExaminerMarks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MarkSheetId = table.Column<int>(type: "int", nullable: false),
                    QuestionId = table.Column<int>(type: "int", nullable: false),
                    RecommendationId = table.Column<int>(type: "int", nullable: true),
                    Marks = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Feedback = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Counts = table.Column<bool>(type: "bit", nullable: true),
                    MarkedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExaminerMarks", x => x.Id);
                    table.CheckConstraint("CK_ExaminerMarks_Marks", "[Marks] >= 0");
                    table.ForeignKey(
                        name: "FK_ExaminerMarks_MarkRecommendations_RecommendationId",
                        column: x => x.RecommendationId,
                        principalTable: "MarkRecommendations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExaminerMarks_MarkSheets_MarkSheetId",
                        column: x => x.MarkSheetId,
                        principalTable: "MarkSheets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ExaminerMarks_Questions_QuestionId",
                        column: x => x.QuestionId,
                        principalTable: "Questions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "Permissions",
                columns: new[] { "Id", "Code", "Description", "Module", "Name" },
                values: new object[,]
                {
                    { 38, "Evaluations.View", "See AI recommendations, examiner marks and student reports.", "Evaluation", "View evaluations" },
                    { 39, "Evaluations.Run", "Send answer books for AI evaluation, or evaluate one again.", "Evaluation", "Run AI evaluation" },
                    { 40, "Evaluations.Mark", "Confirm or change the marks of answer books allocated to oneself, and submit them.", "Evaluation", "Mark answer books" }
                });

            migrationBuilder.InsertData(
                table: "RolePermissions",
                columns: new[] { "PermissionId", "RoleId" },
                values: new object[,]
                {
                    { 38, 1 },
                    { 39, 1 },
                    { 40, 1 },
                    { 38, 2 },
                    { 39, 2 },
                    { 40, 4 },
                    { 38, 5 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_EvaluationRuns_AnswerBookId_Id",
                table: "EvaluationRuns",
                columns: new[] { "AnswerBookId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_EvaluationRuns_AnswerKeyId",
                table: "EvaluationRuns",
                column: "AnswerKeyId");

            migrationBuilder.CreateIndex(
                name: "IX_EvaluationRuns_PaperVersionId",
                table: "EvaluationRuns",
                column: "PaperVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_EvaluationRuns_RequestedBy",
                table: "EvaluationRuns",
                column: "RequestedBy");

            migrationBuilder.CreateIndex(
                name: "IX_EvaluationRuns_RubricId",
                table: "EvaluationRuns",
                column: "RubricId");

            migrationBuilder.CreateIndex(
                name: "IX_EvaluationRuns_Status_Id",
                table: "EvaluationRuns",
                columns: new[] { "Status", "Id" });

            migrationBuilder.CreateIndex(
                name: "UX_EvaluationRuns_Active",
                table: "EvaluationRuns",
                column: "AnswerBookId",
                unique: true,
                filter: "[Status] IN ('Queued', 'Running')");

            migrationBuilder.CreateIndex(
                name: "IX_ExaminerMarks_MarkSheetId_QuestionId",
                table: "ExaminerMarks",
                columns: new[] { "MarkSheetId", "QuestionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExaminerMarks_QuestionId",
                table: "ExaminerMarks",
                column: "QuestionId");

            migrationBuilder.CreateIndex(
                name: "IX_ExaminerMarks_RecommendationId",
                table: "ExaminerMarks",
                column: "RecommendationId");

            migrationBuilder.CreateIndex(
                name: "IX_MarkRecommendations_QuestionId",
                table: "MarkRecommendations",
                column: "QuestionId");

            migrationBuilder.CreateIndex(
                name: "IX_MarkRecommendations_RunId_QuestionId",
                table: "MarkRecommendations",
                columns: new[] { "RunId", "QuestionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MarkSheets_AnswerBookId",
                table: "MarkSheets",
                column: "AnswerBookId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MarkSheets_ExaminerId_Status",
                table: "MarkSheets",
                columns: new[] { "ExaminerId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_MarkSheets_IsActive",
                table: "MarkSheets",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_MarkSheets_PaperVersionId",
                table: "MarkSheets",
                column: "PaperVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_MarkSheets_RubricId",
                table: "MarkSheets",
                column: "RubricId");

            // Recommendations are append-only, and submitted marks are locked, by the database as well.
            migrationBuilder.Sql("""
                EXEC(N'CREATE TRIGGER [dbo].[TR_MarkRecommendations_Immutable] ON [dbo].[MarkRecommendations] AFTER UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
                    THROW 51000, ''AI recommendations cannot be changed or deleted.'', 1;
                END');
                """);
            migrationBuilder.Sql("""
                EXEC(N'CREATE TRIGGER [dbo].[TR_ExaminerMarks_Locked] ON [dbo].[ExaminerMarks] AFTER INSERT, UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF NOT EXISTS (SELECT 1 FROM [dbo].[MarkSheets] s WHERE s.[Status] = ''Submitted''
                        AND (s.[Id] IN (SELECT [MarkSheetId] FROM inserted) OR s.[Id] IN (SELECT [MarkSheetId] FROM deleted))) RETURN;
                    THROW 51000, ''Submitted marks cannot be changed.'', 1;
                END');
                """);
            migrationBuilder.Sql("""
                EXEC(N'CREATE TRIGGER [dbo].[TR_MarkSheets_Locked] ON [dbo].[MarkSheets] AFTER UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF NOT EXISTS (SELECT 1 FROM deleted WHERE [Status] = ''Submitted'') RETURN;
                    THROW 51000, ''Submitted marks cannot be changed.'', 1;
                END');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ExaminerMarks");

            migrationBuilder.DropTable(
                name: "MarkRecommendations");

            migrationBuilder.DropTable(
                name: "MarkSheets");

            migrationBuilder.DropTable(
                name: "EvaluationRuns");

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 38, 1 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 39, 1 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 40, 1 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 38, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 39, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 40, 4 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 38, 5 });

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 38);

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 39);

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 40);

            migrationBuilder.DropColumn(
                name: "BarcodePageNumber",
                table: "AnswerBookPages");

            migrationBuilder.DropColumn(
                name: "BarcodeStatus",
                table: "AnswerBookPages");

            migrationBuilder.DropColumn(
                name: "BarcodeValue",
                table: "AnswerBookPages");
        }
    }
}
