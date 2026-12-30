using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace GradeX.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AnswerCheckingWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CheckingQuestionPapers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Number = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SubjectCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ExaminationName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    PageCount = table.Column<int>(type: "int", nullable: false),
                    Sha256 = table.Column<string>(type: "char(64)", unicode: false, fixedLength: true, maxLength: 64, nullable: false),
                    StorageKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Engine = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ReadError = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ReadMilliseconds = table.Column<int>(type: "int", nullable: false),
                    Instructions = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ReadyAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    ReadyBy = table.Column<int>(type: "int", nullable: true),
                    ReplacedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    ReplacedBy = table.Column<int>(type: "int", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    CreatedBy = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    UpdatedBy = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CheckingQuestionPapers", x => x.Id);
                    table.CheckConstraint("CK_CheckingQuestionPapers_Ready", "[Status] <> 'Ready' OR ([ReadyAt] IS NOT NULL AND [ReadyBy] IS NOT NULL)");
                    table.CheckConstraint("CK_CheckingQuestionPapers_Replaced", "[Status] <> 'Replaced' OR ([ReplacedAt] IS NOT NULL AND [ReplacedBy] IS NOT NULL)");
                    table.CheckConstraint("CK_CheckingQuestionPapers_Version", "[Version] >= 1");
                    table.ForeignKey(
                        name: "FK_CheckingQuestionPapers_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CheckingQuestionPapers_Users_ReadyBy",
                        column: x => x.ReadyBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CheckingQuestionPapers_Users_ReplacedBy",
                        column: x => x.ReplacedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CheckingQuestions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CheckingQuestionPaperId = table.Column<int>(type: "int", nullable: false),
                    Sequence = table.Column<int>(type: "int", nullable: false),
                    Part = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PartAttemptCount = table.Column<int>(type: "int", nullable: true),
                    Number = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Text = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    Marks = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    Confidence = table.Column<double>(type: "float", nullable: false),
                    ReviewReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Checked = table.Column<bool>(type: "bit", nullable: false),
                    Corrected = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CheckingQuestions", x => x.Id);
                    table.CheckConstraint("CK_CheckingQuestions_Attempt", "[PartAttemptCount] IS NULL OR [PartAttemptCount] >= 1");
                    table.CheckConstraint("CK_CheckingQuestions_Confidence", "[Confidence] >= 0 AND [Confidence] <= 1");
                    table.CheckConstraint("CK_CheckingQuestions_Marks", "[Marks] >= 0");
                    table.ForeignKey(
                        name: "FK_CheckingQuestions_CheckingQuestionPapers_CheckingQuestionPaperId",
                        column: x => x.CheckingQuestionPaperId,
                        principalTable: "CheckingQuestionPapers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StudentAnswerSubmissions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Number = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    FrontPageScanId = table.Column<int>(type: "int", nullable: false),
                    RollNumber = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SubjectCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    SubjectName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    ExaminationName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    PaperType = table.Column<string>(type: "nvarchar(5)", maxLength: 5, nullable: true),
                    QuestionPaperId = table.Column<int>(type: "int", nullable: true),
                    SentAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    SentBy = table.Column<int>(type: "int", nullable: true),
                    Runs = table.Column<int>(type: "int", nullable: false),
                    AiEngine = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    AiError = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    EvaluatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    InputTokens = table.Column<long>(type: "bigint", nullable: false),
                    OutputTokens = table.Column<long>(type: "bigint", nullable: false),
                    SubmittedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    SubmittedBy = table.Column<int>(type: "int", nullable: true),
                    ApprovedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    ApprovedBy = table.Column<int>(type: "int", nullable: true),
                    FinalMarks = table.Column<decimal>(type: "decimal(7,2)", precision: 7, scale: 2, nullable: true),
                    MaximumMarks = table.Column<decimal>(type: "decimal(7,2)", precision: 7, scale: 2, nullable: true),
                    CancelledAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    CancelledBy = table.Column<int>(type: "int", nullable: true),
                    CancelReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    CreatedBy = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    UpdatedBy = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentAnswerSubmissions", x => x.Id);
                    table.CheckConstraint("CK_StudentAnswerSubmissions_Approved", "[Status] <> 'Approved' OR ([ApprovedAt] IS NOT NULL AND [ApprovedBy] IS NOT NULL AND [FinalMarks] IS NOT NULL AND [QuestionPaperId] IS NOT NULL)");
                    table.CheckConstraint("CK_StudentAnswerSubmissions_Approver", "[ApprovedBy] IS NULL OR ([ApprovedBy] <> [CreatedBy] AND [ApprovedBy] <> ISNULL([SentBy], 0) AND [ApprovedBy] <> ISNULL([SubmittedBy], 0))");
                    table.CheckConstraint("CK_StudentAnswerSubmissions_Cancelled", "[Status] <> 'Cancelled' OR [CancelledAt] IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_StudentAnswerSubmissions_CheckingQuestionPapers_QuestionPaperId",
                        column: x => x.QuestionPaperId,
                        principalTable: "CheckingQuestionPapers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StudentAnswerSubmissions_FrontPageScans_FrontPageScanId",
                        column: x => x.FrontPageScanId,
                        principalTable: "FrontPageScans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StudentAnswerSubmissions_Users_ApprovedBy",
                        column: x => x.ApprovedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StudentAnswerSubmissions_Users_CancelledBy",
                        column: x => x.CancelledBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StudentAnswerSubmissions_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StudentAnswerSubmissions_Users_SentBy",
                        column: x => x.SentBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StudentAnswerSubmissions_Users_SubmittedBy",
                        column: x => x.SubmittedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SubmissionAiMarks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SubmissionId = table.Column<int>(type: "int", nullable: false),
                    Run = table.Column<int>(type: "int", nullable: false),
                    QuestionId = table.Column<int>(type: "int", nullable: false),
                    Answered = table.Column<bool>(type: "bit", nullable: false),
                    Marks = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    MaximumMarks = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    Transcript = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Pages = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ReadingConfidence = table.Column<double>(type: "float", nullable: false),
                    MarkingConfidence = table.Column<double>(type: "float", nullable: false),
                    Reasoning = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Feedback = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ReviewReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubmissionAiMarks", x => x.Id);
                    table.CheckConstraint("CK_SubmissionAiMarks_Marks", "[Marks] >= 0 AND [Marks] <= [MaximumMarks]");
                    table.ForeignKey(
                        name: "FK_SubmissionAiMarks_CheckingQuestions_QuestionId",
                        column: x => x.QuestionId,
                        principalTable: "CheckingQuestions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubmissionAiMarks_StudentAnswerSubmissions_SubmissionId",
                        column: x => x.SubmissionId,
                        principalTable: "StudentAnswerSubmissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SubmissionCheckedMarks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SubmissionId = table.Column<int>(type: "int", nullable: false),
                    QuestionId = table.Column<int>(type: "int", nullable: false),
                    Marks = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CheckedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    CheckedBy = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubmissionCheckedMarks", x => x.Id);
                    table.CheckConstraint("CK_SubmissionCheckedMarks_Marks", "[Marks] >= 0");
                    table.ForeignKey(
                        name: "FK_SubmissionCheckedMarks_CheckingQuestions_QuestionId",
                        column: x => x.QuestionId,
                        principalTable: "CheckingQuestions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubmissionCheckedMarks_StudentAnswerSubmissions_SubmissionId",
                        column: x => x.SubmissionId,
                        principalTable: "StudentAnswerSubmissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubmissionCheckedMarks_Users_CheckedBy",
                        column: x => x.CheckedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SubmissionDecisions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SubmissionId = table.Column<int>(type: "int", nullable: false),
                    Decision = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Marks = table.Column<decimal>(type: "decimal(7,2)", precision: 7, scale: 2, nullable: true),
                    DecidedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    DecidedBy = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubmissionDecisions", x => x.Id);
                    table.CheckConstraint("CK_SubmissionDecisions_Reason", "[Decision] = 'Approved' OR [Reason] IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_SubmissionDecisions_StudentAnswerSubmissions_SubmissionId",
                        column: x => x.SubmissionId,
                        principalTable: "StudentAnswerSubmissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubmissionDecisions_Users_DecidedBy",
                        column: x => x.DecidedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SubmissionPages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SubmissionId = table.Column<int>(type: "int", nullable: false),
                    PageNumber = table.Column<int>(type: "int", nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    FilePage = table.Column<int>(type: "int", nullable: false),
                    StorageKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ThumbnailKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Sha256 = table.Column<string>(type: "char(64)", unicode: false, fixedLength: true, maxLength: 64, nullable: false),
                    UploadedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    UploadedBy = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubmissionPages", x => x.Id);
                    table.CheckConstraint("CK_SubmissionPages_Number", "[PageNumber] >= 2 OR [PageNumber] < 0");
                    table.ForeignKey(
                        name: "FK_SubmissionPages_StudentAnswerSubmissions_SubmissionId",
                        column: x => x.SubmissionId,
                        principalTable: "StudentAnswerSubmissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubmissionPages_Users_UploadedBy",
                        column: x => x.UploadedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "Permissions",
                columns: new[] { "Id", "Code", "Description", "Module", "Name" },
                values: new object[,]
                {
                    { 49, "Checking.View", "See answer books started from a front page, their question paper, pages and marks.", "Answer checking", "View answer checking" },
                    { 50, "Checking.Upload", "Start checking from a front page, upload the question paper and the answer pages, and send them to AI checking.", "Answer checking", "Upload and send to AI checking" },
                    { 51, "Checking.Mark", "Check the AI's marks question by question, change a mark with a reason, and send the marks for approval.", "Answer checking", "Check AI marks" }
                });

            migrationBuilder.InsertData(
                table: "RolePermissions",
                columns: new[] { "PermissionId", "RoleId" },
                values: new object[,]
                {
                    { 49, 1 },
                    { 50, 1 },
                    { 51, 1 },
                    { 49, 2 },
                    { 50, 2 },
                    { 51, 2 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_CheckingQuestionPapers_CreatedBy",
                table: "CheckingQuestionPapers",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_CheckingQuestionPapers_IsActive",
                table: "CheckingQuestionPapers",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_CheckingQuestionPapers_Number",
                table: "CheckingQuestionPapers",
                column: "Number",
                unique: true,
                filter: "[Number] <> ''");

            migrationBuilder.CreateIndex(
                name: "IX_CheckingQuestionPapers_ReadyBy",
                table: "CheckingQuestionPapers",
                column: "ReadyBy");

            migrationBuilder.CreateIndex(
                name: "IX_CheckingQuestionPapers_ReplacedBy",
                table: "CheckingQuestionPapers",
                column: "ReplacedBy");

            migrationBuilder.CreateIndex(
                name: "IX_CheckingQuestionPapers_SubjectCode_Status",
                table: "CheckingQuestionPapers",
                columns: new[] { "SubjectCode", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_CheckingQuestionPapers_Ready",
                table: "CheckingQuestionPapers",
                columns: new[] { "SubjectCode", "ExaminationName" },
                unique: true,
                filter: "[Status] = 'Ready'");

            migrationBuilder.CreateIndex(
                name: "IX_CheckingQuestions_CheckingQuestionPaperId_Sequence",
                table: "CheckingQuestions",
                columns: new[] { "CheckingQuestionPaperId", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentAnswerSubmissions_ApprovedBy",
                table: "StudentAnswerSubmissions",
                column: "ApprovedBy");

            migrationBuilder.CreateIndex(
                name: "IX_StudentAnswerSubmissions_CancelledBy",
                table: "StudentAnswerSubmissions",
                column: "CancelledBy");

            migrationBuilder.CreateIndex(
                name: "IX_StudentAnswerSubmissions_CreatedBy",
                table: "StudentAnswerSubmissions",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_StudentAnswerSubmissions_IsActive",
                table: "StudentAnswerSubmissions",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_StudentAnswerSubmissions_Number",
                table: "StudentAnswerSubmissions",
                column: "Number",
                unique: true,
                filter: "[Number] <> ''");

            migrationBuilder.CreateIndex(
                name: "IX_StudentAnswerSubmissions_QuestionPaperId",
                table: "StudentAnswerSubmissions",
                column: "QuestionPaperId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentAnswerSubmissions_RollNumber_SubjectCode",
                table: "StudentAnswerSubmissions",
                columns: new[] { "RollNumber", "SubjectCode" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentAnswerSubmissions_SentBy",
                table: "StudentAnswerSubmissions",
                column: "SentBy");

            migrationBuilder.CreateIndex(
                name: "IX_StudentAnswerSubmissions_Status_CreatedAt",
                table: "StudentAnswerSubmissions",
                columns: new[] { "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentAnswerSubmissions_SubmittedBy",
                table: "StudentAnswerSubmissions",
                column: "SubmittedBy");

            migrationBuilder.CreateIndex(
                name: "UX_StudentAnswerSubmissions_FrontPage",
                table: "StudentAnswerSubmissions",
                column: "FrontPageScanId",
                unique: true,
                filter: "[Status] <> 'Cancelled'");

            migrationBuilder.CreateIndex(
                name: "IX_SubmissionAiMarks_QuestionId",
                table: "SubmissionAiMarks",
                column: "QuestionId");

            migrationBuilder.CreateIndex(
                name: "IX_SubmissionAiMarks_SubmissionId_Run_QuestionId",
                table: "SubmissionAiMarks",
                columns: new[] { "SubmissionId", "Run", "QuestionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubmissionCheckedMarks_CheckedBy",
                table: "SubmissionCheckedMarks",
                column: "CheckedBy");

            migrationBuilder.CreateIndex(
                name: "IX_SubmissionCheckedMarks_QuestionId",
                table: "SubmissionCheckedMarks",
                column: "QuestionId");

            migrationBuilder.CreateIndex(
                name: "IX_SubmissionCheckedMarks_SubmissionId_QuestionId",
                table: "SubmissionCheckedMarks",
                columns: new[] { "SubmissionId", "QuestionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubmissionDecisions_DecidedBy",
                table: "SubmissionDecisions",
                column: "DecidedBy");

            migrationBuilder.CreateIndex(
                name: "IX_SubmissionDecisions_SubmissionId",
                table: "SubmissionDecisions",
                column: "SubmissionId");

            migrationBuilder.CreateIndex(
                name: "IX_SubmissionPages_SubmissionId_PageNumber",
                table: "SubmissionPages",
                columns: new[] { "SubmissionId", "PageNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubmissionPages_UploadedBy",
                table: "SubmissionPages",
                column: "UploadedBy");

            // Every Exam Admin gets the three-step checking flow (user decision, 2026-12-30); the Super Admin can untick it per person.
            migrationBuilder.Sql("""
                INSERT INTO [UserPermissions] ([UserId], [PermissionId], [GrantedAt], [GrantedBy])
                SELECT ur.[UserId], p.[Id], SYSUTCDATETIME(), NULL
                FROM [UserRoles] ur
                JOIN [Users] u ON u.[Id] = ur.[UserId]
                CROSS JOIN (VALUES (49), (50), (51)) p([Id])
                WHERE ur.[RoleId] = 2 AND u.[DeletedAt] IS NULL
                  AND NOT EXISTS (SELECT 1 FROM [UserPermissions] x WHERE x.[UserId] = ur.[UserId] AND x.[PermissionId] = p.[Id]);
                """);

            // What is confirmed, sent or approved is locked by the database too, not only by the application.
            migrationBuilder.Sql("""
                EXEC(N'CREATE TRIGGER [dbo].[TR_CheckingQuestionPapers_Locked] ON [dbo].[CheckingQuestionPapers] AFTER UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF EXISTS (SELECT 1 FROM deleted WHERE [Status] = ''Replaced'')
                        THROW 51000, ''A replaced question paper cannot be changed or deleted.'', 1;
                    IF EXISTS (SELECT 1 FROM deleted d LEFT JOIN inserted i ON i.[Id] = d.[Id] WHERE d.[Status] = ''Ready'' AND (i.[Id] IS NULL OR i.[Status] <> ''Replaced''
                        OR i.[SubjectCode] <> d.[SubjectCode] OR ISNULL(i.[ExaminationName], N'''') <> ISNULL(d.[ExaminationName], N'''') OR i.[StorageKey] <> d.[StorageKey]
                        OR ISNULL(i.[Instructions], N'''') <> ISNULL(d.[Instructions], N'''') OR i.[Version] <> d.[Version] OR i.[ReadyBy] <> d.[ReadyBy]))
                        THROW 51000, ''A confirmed question paper cannot be changed or deleted; it can only be replaced.'', 1;
                END');
                """);
            migrationBuilder.Sql("""
                EXEC(N'CREATE TRIGGER [dbo].[TR_CheckingQuestions_Locked] ON [dbo].[CheckingQuestions] AFTER INSERT, UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF EXISTS (SELECT 1 FROM (SELECT [CheckingQuestionPaperId] FROM inserted UNION SELECT [CheckingQuestionPaperId] FROM deleted) q
                        JOIN [dbo].[CheckingQuestionPapers] p ON p.[Id] = q.[CheckingQuestionPaperId] WHERE p.[Status] IN (''Ready'', ''Replaced''))
                        THROW 51000, ''The questions of a confirmed question paper cannot be changed.'', 1;
                END');
                """);
            migrationBuilder.Sql("""
                EXEC(N'CREATE TRIGGER [dbo].[TR_StudentAnswerSubmissions_Approved] ON [dbo].[StudentAnswerSubmissions] AFTER UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF EXISTS (SELECT 1 FROM deleted WHERE [Status] = ''Approved'')
                        THROW 51000, ''The marks of this answer book are approved and final.'', 1;
                END');
                """);
            migrationBuilder.Sql("""
                EXEC(N'CREATE TRIGGER [dbo].[TR_SubmissionPages_Locked] ON [dbo].[SubmissionPages] AFTER INSERT, UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF EXISTS (SELECT 1 FROM (SELECT [SubmissionId] FROM inserted UNION SELECT [SubmissionId] FROM deleted) x
                        JOIN [dbo].[StudentAnswerSubmissions] s ON s.[Id] = x.[SubmissionId] WHERE s.[Status] NOT IN (''Draft'', ''AiFailed''))
                        THROW 51000, ''The pages of an answer book sent to AI checking cannot be changed.'', 1;
                END');
                """);
            migrationBuilder.Sql("""
                EXEC(N'CREATE TRIGGER [dbo].[TR_SubmissionAiMarks_Immutable] ON [dbo].[SubmissionAiMarks] AFTER UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
                    THROW 51000, ''AI recommendations are kept as they were given and cannot be changed or deleted.'', 1;
                END');
                """);
            migrationBuilder.Sql("""
                EXEC(N'CREATE TRIGGER [dbo].[TR_SubmissionCheckedMarks_Locked] ON [dbo].[SubmissionCheckedMarks] AFTER INSERT, UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF EXISTS (SELECT 1 FROM (SELECT [SubmissionId] FROM inserted UNION SELECT [SubmissionId] FROM deleted) x
                        JOIN [dbo].[StudentAnswerSubmissions] s ON s.[Id] = x.[SubmissionId] WHERE s.[Status] = ''Approved'')
                        THROW 51000, ''The marks of this answer book are approved and final.'', 1;
                END');
                """);
            migrationBuilder.Sql("""
                EXEC(N'CREATE TRIGGER [dbo].[TR_SubmissionDecisions_Immutable] ON [dbo].[SubmissionDecisions] AFTER UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
                    THROW 51000, ''Approval decisions cannot be changed or deleted.'', 1;
                END');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SubmissionAiMarks");

            migrationBuilder.DropTable(
                name: "SubmissionCheckedMarks");

            migrationBuilder.DropTable(
                name: "SubmissionDecisions");

            migrationBuilder.DropTable(
                name: "SubmissionPages");

            migrationBuilder.DropTable(
                name: "CheckingQuestions");

            migrationBuilder.DropTable(
                name: "StudentAnswerSubmissions");

            migrationBuilder.DropTable(
                name: "CheckingQuestionPapers");

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 49, 1 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 50, 1 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 51, 1 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 49, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 50, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 51, 2 });

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 49);

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 50);

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 51);
        }
    }
}
