using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace GradeX.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ResultCompilation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ResultBatches",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Number = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ExaminationId = table.Column<int>(type: "int", nullable: false),
                    TechnologyId = table.Column<int>(type: "int", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CompiledAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    CompiledBy = table.Column<int>(type: "int", nullable: false),
                    Candidates = table.Column<int>(type: "int", nullable: false),
                    Completed = table.Column<int>(type: "int", nullable: false),
                    ValidationPassed = table.Column<bool>(type: "bit", nullable: true),
                    ValidatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    DiscardReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    CreatedBy = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    UpdatedBy = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResultBatches", x => x.Id);
                    table.CheckConstraint("CK_ResultBatches_Discarded", "[Status] <> 'Discarded' OR [DiscardReason] IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_ResultBatches_Examinations_ExaminationId",
                        column: x => x.ExaminationId,
                        principalTable: "Examinations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ResultBatches_Technologies_TechnologyId",
                        column: x => x.TechnologyId,
                        principalTable: "Technologies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ResultBatches_Users_CompiledBy",
                        column: x => x.CompiledBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CandidateResults",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BatchId = table.Column<int>(type: "int", nullable: false),
                    RegistrationId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ObtainedMarks = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    MaximumMarks = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false),
                    Percentage = table.Column<decimal>(type: "decimal(7,4)", precision: 7, scale: 4, nullable: true),
                    CompiledAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CandidateResults", x => x.Id);
                    table.CheckConstraint("CK_CandidateResults_Marks", "[ObtainedMarks] IS NULL OR ([ObtainedMarks] >= 0 AND [ObtainedMarks] <= [MaximumMarks])");
                    table.CheckConstraint("CK_CandidateResults_Percentage", "[Percentage] IS NULL OR ([Percentage] >= 0 AND [Percentage] <= 100)");
                    table.ForeignKey(
                        name: "FK_CandidateResults_ExamRegistrations_RegistrationId",
                        column: x => x.RegistrationId,
                        principalTable: "ExamRegistrations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CandidateResults_ResultBatches_BatchId",
                        column: x => x.BatchId,
                        principalTable: "ResultBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ResultValidationRuns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BatchId = table.Column<int>(type: "int", nullable: false),
                    RunAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    RunBy = table.Column<int>(type: "int", nullable: false),
                    Passed = table.Column<bool>(type: "bit", nullable: false),
                    Checks = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResultValidationRuns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ResultValidationRuns_ResultBatches_BatchId",
                        column: x => x.BatchId,
                        principalTable: "ResultBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ResultValidationRuns_Users_RunBy",
                        column: x => x.RunBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CandidateSubjectResults",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CandidateResultId = table.Column<int>(type: "int", nullable: false),
                    RegistrationSubjectId = table.Column<int>(type: "int", nullable: false),
                    ExaminationSubjectId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    MarkSheetId = table.Column<int>(type: "int", nullable: true),
                    AnswerBookId = table.Column<int>(type: "int", nullable: true),
                    ObtainedMarks = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: true),
                    PaperMaximumMarks = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: true),
                    MaximumMarks = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    ApprovedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    ApprovedBy = table.Column<int>(type: "int", nullable: true),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CandidateSubjectResults", x => x.Id);
                    table.CheckConstraint("CK_CandidateSubjectResults_Marks", "[ObtainedMarks] IS NULL OR [ObtainedMarks] >= 0");
                    table.ForeignKey(
                        name: "FK_CandidateSubjectResults_AnswerBooks_AnswerBookId",
                        column: x => x.AnswerBookId,
                        principalTable: "AnswerBooks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CandidateSubjectResults_CandidateResults_CandidateResultId",
                        column: x => x.CandidateResultId,
                        principalTable: "CandidateResults",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CandidateSubjectResults_ExaminationSubjects_ExaminationSubjectId",
                        column: x => x.ExaminationSubjectId,
                        principalTable: "ExaminationSubjects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CandidateSubjectResults_MarkSheets_MarkSheetId",
                        column: x => x.MarkSheetId,
                        principalTable: "MarkSheets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CandidateSubjectResults_RegistrationSubjects_RegistrationSubjectId",
                        column: x => x.RegistrationSubjectId,
                        principalTable: "RegistrationSubjects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CandidateSubjectResults_Users_ApprovedBy",
                        column: x => x.ApprovedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ResultValidationExceptions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RunId = table.Column<int>(type: "int", nullable: false),
                    CandidateResultId = table.Column<int>(type: "int", nullable: true),
                    SubjectResultId = table.Column<int>(type: "int", nullable: true),
                    RollNumber = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    SubjectCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Category = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Check = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Message = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResultValidationExceptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ResultValidationExceptions_ResultValidationRuns_RunId",
                        column: x => x.RunId,
                        principalTable: "ResultValidationRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "Permissions",
                columns: new[] { "Id", "Code", "Description", "Module", "Name" },
                values: new object[,]
                {
                    { 43, "Results.View", "See approved subject marks, compiled results and their validation.", "Results", "View results" },
                    { 44, "Results.Compile", "Compile candidate results from approved marks, recompile, validate, export and discard draft batches.", "Results", "Compile results" }
                });

            migrationBuilder.InsertData(
                table: "RolePermissions",
                columns: new[] { "PermissionId", "RoleId" },
                values: new object[,]
                {
                    { 43, 1 },
                    { 44, 1 },
                    { 43, 2 },
                    { 44, 2 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_CandidateResults_BatchId_RegistrationId",
                table: "CandidateResults",
                columns: new[] { "BatchId", "RegistrationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CandidateResults_RegistrationId",
                table: "CandidateResults",
                column: "RegistrationId");

            migrationBuilder.CreateIndex(
                name: "IX_CandidateSubjectResults_AnswerBookId",
                table: "CandidateSubjectResults",
                column: "AnswerBookId");

            migrationBuilder.CreateIndex(
                name: "IX_CandidateSubjectResults_ApprovedBy",
                table: "CandidateSubjectResults",
                column: "ApprovedBy");

            migrationBuilder.CreateIndex(
                name: "IX_CandidateSubjectResults_CandidateResultId_RegistrationSubjectId",
                table: "CandidateSubjectResults",
                columns: new[] { "CandidateResultId", "RegistrationSubjectId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CandidateSubjectResults_ExaminationSubjectId",
                table: "CandidateSubjectResults",
                column: "ExaminationSubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_CandidateSubjectResults_MarkSheetId",
                table: "CandidateSubjectResults",
                column: "MarkSheetId");

            migrationBuilder.CreateIndex(
                name: "IX_CandidateSubjectResults_RegistrationSubjectId",
                table: "CandidateSubjectResults",
                column: "RegistrationSubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_ResultBatches_CompiledBy",
                table: "ResultBatches",
                column: "CompiledBy");

            migrationBuilder.CreateIndex(
                name: "IX_ResultBatches_ExaminationId_Status",
                table: "ResultBatches",
                columns: new[] { "ExaminationId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_ResultBatches_IsActive",
                table: "ResultBatches",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_ResultBatches_Number",
                table: "ResultBatches",
                column: "Number",
                unique: true,
                filter: "[Number] <> ''");

            migrationBuilder.CreateIndex(
                name: "IX_ResultBatches_TechnologyId",
                table: "ResultBatches",
                column: "TechnologyId");

            migrationBuilder.CreateIndex(
                name: "IX_ResultValidationExceptions_RunId_Category",
                table: "ResultValidationExceptions",
                columns: new[] { "RunId", "Category" });

            migrationBuilder.CreateIndex(
                name: "IX_ResultValidationRuns_BatchId_RunAt",
                table: "ResultValidationRuns",
                columns: new[] { "BatchId", "RunAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ResultValidationRuns_RunBy",
                table: "ResultValidationRuns",
                column: "RunBy");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CandidateSubjectResults");

            migrationBuilder.DropTable(
                name: "ResultValidationExceptions");

            migrationBuilder.DropTable(
                name: "CandidateResults");

            migrationBuilder.DropTable(
                name: "ResultValidationRuns");

            migrationBuilder.DropTable(
                name: "ResultBatches");

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 43, 1 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 44, 1 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 43, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 44, 2 });

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 43);

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 44);
        }
    }
}
