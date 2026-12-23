using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GradeX.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AnswerReadingAndMapping : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "NotBefore",
                table: "EvaluationRuns",
                type: "datetime2(3)",
                precision: 3,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ReadingId",
                table: "EvaluationRuns",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AnswerReadings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AnswerBookId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    NotBefore = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    PaperVersionId = table.Column<int>(type: "int", nullable: false),
                    Engine = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Error = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    InputTokens = table.Column<long>(type: "bigint", nullable: false),
                    OutputTokens = table.Column<long>(type: "bigint", nullable: false),
                    PagesSent = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    PagesWithheld = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    RequestedBy = table.Column<int>(type: "int", nullable: true),
                    RequestedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    StartedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    SentForMarkingAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    SentForMarkingBy = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnswerReadings", x => x.Id);
                    table.CheckConstraint("CK_AnswerReadings_Completed", "[Status] <> 'Completed' OR ([CompletedAt] IS NOT NULL AND [Engine] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_AnswerReadings_AnswerBooks_AnswerBookId",
                        column: x => x.AnswerBookId,
                        principalTable: "AnswerBooks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AnswerReadings_PaperVersions_PaperVersionId",
                        column: x => x.PaperVersionId,
                        principalTable: "PaperVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AnswerReadings_Users_RequestedBy",
                        column: x => x.RequestedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AnswerReadings_Users_SentForMarkingBy",
                        column: x => x.SentForMarkingBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EvaluationSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    ReliableConfidence = table.Column<decimal>(type: "decimal(3,2)", precision: 3, scale: 2, nullable: false),
                    AutoConfirmMappings = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedBy = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EvaluationSettings", x => x.Id);
                    table.CheckConstraint("CK_EvaluationSettings_Confidence", "[ReliableConfidence] >= 0.5 AND [ReliableConfidence] <= 0.99");
                    table.CheckConstraint("CK_EvaluationSettings_Single", "[Id] = 1");
                    table.ForeignKey(
                        name: "FK_EvaluationSettings_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReadAnswers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ReadingId = table.Column<int>(type: "int", nullable: false),
                    Sequence = table.Column<int>(type: "int", nullable: false),
                    Pages = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Transcript = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CorrectedTranscript = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ReadingConfidence = table.Column<decimal>(type: "decimal(4,3)", precision: 4, scale: 3, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    SuggestedQuestionId = table.Column<int>(type: "int", nullable: true),
                    MappingConfidence = table.Column<decimal>(type: "decimal(4,3)", precision: 4, scale: 3, nullable: false),
                    QuestionId = table.Column<int>(type: "int", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ReviewedBy = table.Column<int>(type: "int", nullable: true),
                    ReviewedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReadAnswers", x => x.Id);
                    table.CheckConstraint("CK_ReadAnswers_Confirmed", "[Status] <> 'Confirmed' OR [QuestionId] IS NOT NULL");
                    table.CheckConstraint("CK_ReadAnswers_NotAnAnswer", "[Status] <> 'NotAnAnswer' OR [QuestionId] IS NULL");
                    table.ForeignKey(
                        name: "FK_ReadAnswers_AnswerReadings_ReadingId",
                        column: x => x.ReadingId,
                        principalTable: "AnswerReadings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReadAnswers_Questions_QuestionId",
                        column: x => x.QuestionId,
                        principalTable: "Questions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReadAnswers_Questions_SuggestedQuestionId",
                        column: x => x.SuggestedQuestionId,
                        principalTable: "Questions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReadAnswers_Users_ReviewedBy",
                        column: x => x.ReviewedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReadAnswerChanges",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ReadAnswerId = table.Column<int>(type: "int", nullable: false),
                    ChangedBy = table.Column<int>(type: "int", nullable: false),
                    ChangedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    FromQuestionId = table.Column<int>(type: "int", nullable: true),
                    ToQuestionId = table.Column<int>(type: "int", nullable: true),
                    FromStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ToStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    TranscriptBefore = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TranscriptAfter = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReadAnswerChanges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReadAnswerChanges_Questions_FromQuestionId",
                        column: x => x.FromQuestionId,
                        principalTable: "Questions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReadAnswerChanges_Questions_ToQuestionId",
                        column: x => x.ToQuestionId,
                        principalTable: "Questions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReadAnswerChanges_ReadAnswers_ReadAnswerId",
                        column: x => x.ReadAnswerId,
                        principalTable: "ReadAnswers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReadAnswerChanges_Users_ChangedBy",
                        column: x => x.ChangedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "EvaluationSettings",
                columns: new[] { "Id", "AutoConfirmMappings", "ReliableConfidence", "UpdatedAt", "UpdatedBy" },
                values: new object[] { 1, true, 0.85m, null, null });

            migrationBuilder.UpdateData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 39,
                column: "Description",
                value: "Send answer books for AI evaluation, check which question each answer belongs to, and send them for marking.");

            migrationBuilder.InsertData(
                table: "Permissions",
                columns: new[] { "Id", "Code", "Description", "Module", "Name" },
                values: new object[] { 41, "Evaluations.Configure", "Set the confidence below which AI results go to a person.", "Evaluation", "Configure evaluation" });

            migrationBuilder.InsertData(
                table: "RolePermissions",
                columns: new[] { "PermissionId", "RoleId" },
                values: new object[] { 41, 1 });

            migrationBuilder.CreateIndex(
                name: "IX_EvaluationRuns_ReadingId",
                table: "EvaluationRuns",
                column: "ReadingId");

            migrationBuilder.CreateIndex(
                name: "IX_AnswerReadings_AnswerBookId_Id",
                table: "AnswerReadings",
                columns: new[] { "AnswerBookId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_AnswerReadings_PaperVersionId",
                table: "AnswerReadings",
                column: "PaperVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_AnswerReadings_RequestedBy",
                table: "AnswerReadings",
                column: "RequestedBy");

            migrationBuilder.CreateIndex(
                name: "IX_AnswerReadings_SentForMarkingBy",
                table: "AnswerReadings",
                column: "SentForMarkingBy");

            migrationBuilder.CreateIndex(
                name: "IX_AnswerReadings_Status_Id",
                table: "AnswerReadings",
                columns: new[] { "Status", "Id" });

            migrationBuilder.CreateIndex(
                name: "UX_AnswerReadings_Active",
                table: "AnswerReadings",
                column: "AnswerBookId",
                unique: true,
                filter: "[Status] IN ('Queued', 'Running')");

            migrationBuilder.CreateIndex(
                name: "IX_EvaluationSettings_UpdatedBy",
                table: "EvaluationSettings",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_ReadAnswerChanges_ChangedBy",
                table: "ReadAnswerChanges",
                column: "ChangedBy");

            migrationBuilder.CreateIndex(
                name: "IX_ReadAnswerChanges_FromQuestionId",
                table: "ReadAnswerChanges",
                column: "FromQuestionId");

            migrationBuilder.CreateIndex(
                name: "IX_ReadAnswerChanges_ReadAnswerId_Id",
                table: "ReadAnswerChanges",
                columns: new[] { "ReadAnswerId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_ReadAnswerChanges_ToQuestionId",
                table: "ReadAnswerChanges",
                column: "ToQuestionId");

            migrationBuilder.CreateIndex(
                name: "IX_ReadAnswers_QuestionId",
                table: "ReadAnswers",
                column: "QuestionId");

            migrationBuilder.CreateIndex(
                name: "IX_ReadAnswers_ReadingId_Sequence",
                table: "ReadAnswers",
                columns: new[] { "ReadingId", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReadAnswers_ReadingId_Status",
                table: "ReadAnswers",
                columns: new[] { "ReadingId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_ReadAnswers_ReviewedBy",
                table: "ReadAnswers",
                column: "ReviewedBy");

            migrationBuilder.CreateIndex(
                name: "IX_ReadAnswers_SuggestedQuestionId",
                table: "ReadAnswers",
                column: "SuggestedQuestionId");

            migrationBuilder.AddForeignKey(
                name: "FK_EvaluationRuns_AnswerReadings_ReadingId",
                table: "EvaluationRuns",
                column: "ReadingId",
                principalTable: "AnswerReadings",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // What the AI read stays as it was: a person's correction goes beside it, and nothing read is ever deleted.
            migrationBuilder.Sql("""
                EXEC(N'CREATE TRIGGER [dbo].[TR_ReadAnswers_KeepOriginal] ON [dbo].[ReadAnswers] AFTER UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
                    IF NOT EXISTS (SELECT 1 FROM inserted) THROW 51000, ''What the AI read cannot be deleted.'', 1;
                    IF UPDATE([ReadingId]) OR UPDATE([Sequence]) OR UPDATE([Pages]) OR UPDATE([Transcript]) OR UPDATE([ReadingConfidence])
                        OR UPDATE([SuggestedQuestionId]) OR UPDATE([MappingConfidence]) OR UPDATE([Note])
                        THROW 51000, ''What the AI read cannot be changed. Store a correction beside it.'', 1;
                END');
                """);
            migrationBuilder.Sql("""
                EXEC(N'CREATE TRIGGER [dbo].[TR_ReadAnswerChanges_Immutable] ON [dbo].[ReadAnswerChanges] AFTER UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
                    THROW 51000, ''The history of answer checks cannot be changed or deleted.'', 1;
                END');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_EvaluationRuns_AnswerReadings_ReadingId",
                table: "EvaluationRuns");

            migrationBuilder.DropTable(
                name: "EvaluationSettings");

            migrationBuilder.DropTable(
                name: "ReadAnswerChanges");

            migrationBuilder.DropTable(
                name: "ReadAnswers");

            migrationBuilder.DropTable(
                name: "AnswerReadings");

            migrationBuilder.DropIndex(
                name: "IX_EvaluationRuns_ReadingId",
                table: "EvaluationRuns");

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 41, 1 });

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 41);

            migrationBuilder.DropColumn(
                name: "NotBefore",
                table: "EvaluationRuns");

            migrationBuilder.DropColumn(
                name: "ReadingId",
                table: "EvaluationRuns");

            migrationBuilder.UpdateData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 39,
                column: "Description",
                value: "Send answer books for AI evaluation, or evaluate one again.");
        }
    }
}
