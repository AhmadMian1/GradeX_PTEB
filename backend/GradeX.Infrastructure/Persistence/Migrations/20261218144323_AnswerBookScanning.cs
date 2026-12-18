using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace GradeX.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AnswerBookScanning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BarcodeInventory",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ExaminationId = table.Column<int>(type: "int", nullable: false),
                    Serial = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Centre = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    VoidReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    CreatedBy = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    UpdatedBy = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BarcodeInventory", x => x.Id);
                    table.CheckConstraint("CK_BarcodeInventory_Voided", "[Status] <> 'Voided' OR [VoidReason] IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_BarcodeInventory_Examinations_ExaminationId",
                        column: x => x.ExaminationId,
                        principalTable: "Examinations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ScanningBatches",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BatchNumber = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ExaminationId = table.Column<int>(type: "int", nullable: false),
                    PaperId = table.Column<int>(type: "int", nullable: false),
                    TechnologyId = table.Column<int>(type: "int", nullable: true),
                    Centre = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ScanDate = table.Column<DateOnly>(type: "date", nullable: false),
                    OperatorId = table.Column<int>(type: "int", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    OpenedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    ClosedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    ClosedBy = table.Column<int>(type: "int", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    CreatedBy = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    UpdatedBy = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScanningBatches", x => x.Id);
                    table.CheckConstraint("CK_ScanningBatches_Closed", "[Status] <> 'Closed' OR [ClosedAt] IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_ScanningBatches_Examinations_ExaminationId",
                        column: x => x.ExaminationId,
                        principalTable: "Examinations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ScanningBatches_Papers_PaperId",
                        column: x => x.PaperId,
                        principalTable: "Papers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ScanningBatches_Technologies_TechnologyId",
                        column: x => x.TechnologyId,
                        principalTable: "Technologies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ScanningBatches_Users_ClosedBy",
                        column: x => x.ClosedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ScanningBatches_Users_OperatorId",
                        column: x => x.OperatorId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AnswerBooks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    BatchId = table.Column<int>(type: "int", nullable: false),
                    ExaminationId = table.Column<int>(type: "int", nullable: false),
                    PaperId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    StatusReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    BarcodeSerial = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    BarcodeInventoryId = table.Column<int>(type: "int", nullable: true),
                    BarcodeValidation = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    RollNumber = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    RegistrationId = table.Column<int>(type: "int", nullable: true),
                    CandidateId = table.Column<int>(type: "int", nullable: true),
                    RegistrationSubjectId = table.Column<int>(type: "int", nullable: true),
                    PaperVersionId = table.Column<int>(type: "int", nullable: true),
                    PageCount = table.Column<int>(type: "int", nullable: false),
                    WrittenPages = table.Column<int>(type: "int", nullable: false),
                    BlankPages = table.Column<int>(type: "int", nullable: false),
                    UnaccountedPages = table.Column<int>(type: "int", nullable: false),
                    InventoryStatus = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    InventoryNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ProcessedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    VerifiedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    ApprovedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    ApprovedBy = table.Column<int>(type: "int", nullable: true),
                    ReadyAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    RejectedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    RejectedBy = table.Column<int>(type: "int", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    CreatedBy = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    UpdatedBy = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnswerBooks", x => x.Id);
                    table.CheckConstraint("CK_AnswerBooks_Approved", "[Status] NOT IN ('Approved', 'ReadyForEvaluation') OR ([ApprovedAt] IS NOT NULL AND [ApprovedBy] IS NOT NULL AND [BarcodeInventoryId] IS NOT NULL AND [RegistrationSubjectId] IS NOT NULL AND [PaperVersionId] IS NOT NULL)");
                    table.CheckConstraint("CK_AnswerBooks_Pages", "[PageCount] >= 0 AND [WrittenPages] >= 0 AND [BlankPages] >= 0 AND [UnaccountedPages] >= 0 AND [WrittenPages] + [BlankPages] + [UnaccountedPages] = [PageCount]");
                    table.CheckConstraint("CK_AnswerBooks_Rejected", "[Status] <> 'Rejected' OR ([RejectedAt] IS NOT NULL AND [RejectedBy] IS NOT NULL)");
                    table.CheckConstraint("CK_AnswerBooks_SeparateApproval", "[ApprovedBy] IS NULL OR [CreatedBy] IS NULL OR [ApprovedBy] <> [CreatedBy]");
                    table.ForeignKey(
                        name: "FK_AnswerBooks_BarcodeInventory_BarcodeInventoryId",
                        column: x => x.BarcodeInventoryId,
                        principalTable: "BarcodeInventory",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AnswerBooks_Candidates_CandidateId",
                        column: x => x.CandidateId,
                        principalTable: "Candidates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AnswerBooks_ExamRegistrations_RegistrationId",
                        column: x => x.RegistrationId,
                        principalTable: "ExamRegistrations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AnswerBooks_Examinations_ExaminationId",
                        column: x => x.ExaminationId,
                        principalTable: "Examinations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AnswerBooks_PaperVersions_PaperVersionId",
                        column: x => x.PaperVersionId,
                        principalTable: "PaperVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AnswerBooks_Papers_PaperId",
                        column: x => x.PaperId,
                        principalTable: "Papers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AnswerBooks_RegistrationSubjects_RegistrationSubjectId",
                        column: x => x.RegistrationSubjectId,
                        principalTable: "RegistrationSubjects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AnswerBooks_ScanningBatches_BatchId",
                        column: x => x.BatchId,
                        principalTable: "ScanningBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AnswerBooks_Users_ApprovedBy",
                        column: x => x.ApprovedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AnswerBooks_Users_RejectedBy",
                        column: x => x.RejectedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AnswerBookBarcodes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AnswerBookId = table.Column<int>(type: "int", nullable: false),
                    Serial = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    Source = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Confidence = table.Column<decimal>(type: "decimal(4,3)", precision: 4, scale: 3, nullable: true),
                    Format = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    PageSequence = table.Column<int>(type: "int", nullable: true),
                    ImageKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Evidence = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Validation = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    UserId = table.Column<int>(type: "int", nullable: true),
                    RecordedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnswerBookBarcodes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AnswerBookBarcodes_AnswerBooks_AnswerBookId",
                        column: x => x.AnswerBookId,
                        principalTable: "AnswerBooks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AnswerBookBarcodes_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BookletApprovalRecords",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AnswerBookId = table.Column<int>(type: "int", nullable: false),
                    Decision = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Comment = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Checklist = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    DecidedBy = table.Column<int>(type: "int", nullable: false),
                    DecidedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookletApprovalRecords", x => x.Id);
                    table.CheckConstraint("CK_BookletApprovalRecords_Comment", "[Decision] = 'Approved' OR [Comment] IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_BookletApprovalRecords_AnswerBooks_AnswerBookId",
                        column: x => x.AnswerBookId,
                        principalTable: "AnswerBooks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookletApprovalRecords_Users_DecidedBy",
                        column: x => x.DecidedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BookletVerificationRecords",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AnswerBookId = table.Column<int>(type: "int", nullable: false),
                    BarcodeIntegrity = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CandidateMatch = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ExaminationMatch = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SubjectMatch = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    PaperMatch = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CoverDataQuality = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Outcome = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Findings = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: false),
                    RequestedBy = table.Column<int>(type: "int", nullable: true),
                    VerifiedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookletVerificationRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BookletVerificationRecords_AnswerBooks_AnswerBookId",
                        column: x => x.AnswerBookId,
                        principalTable: "AnswerBooks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookletVerificationRecords_Users_RequestedBy",
                        column: x => x.RequestedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CoverExtractions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AnswerBookId = table.Column<int>(type: "int", nullable: false),
                    Engine = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CoverPageSequence = table.Column<int>(type: "int", nullable: true),
                    MeanConfidence = table.Column<decimal>(type: "decimal(4,3)", precision: 4, scale: 3, nullable: true),
                    ExtractedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CoverExtractions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CoverExtractions_AnswerBooks_AnswerBookId",
                        column: x => x.AnswerBookId,
                        principalTable: "AnswerBooks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CoverFieldCorrections",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AnswerBookId = table.Column<int>(type: "int", nullable: false),
                    Field = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Type = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    OldValue = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    NewValue = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    OriginalConfidence = table.Column<decimal>(type: "decimal(4,3)", precision: 4, scale: 3, nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    UserId = table.Column<int>(type: "int", nullable: true),
                    OccurredAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CoverFieldCorrections", x => x.Id);
                    table.CheckConstraint("CK_CoverFieldCorrections_Reason", "[Type] <> 'Corrected' OR [UserId] IS NULL OR [Reason] IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_CoverFieldCorrections_AnswerBooks_AnswerBookId",
                        column: x => x.AnswerBookId,
                        principalTable: "AnswerBooks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CoverFieldCorrections_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CoverFields",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AnswerBookId = table.Column<int>(type: "int", nullable: false),
                    Field = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Value = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    ExtractedValue = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Confidence = table.Column<decimal>(type: "decimal(4,3)", precision: 4, scale: 3, nullable: true),
                    Evidence = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ImageKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IsConfirmed = table.Column<bool>(type: "bit", nullable: false),
                    ConfirmedBy = table.Column<int>(type: "int", nullable: true),
                    ConfirmedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CoverFields", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CoverFields_AnswerBooks_AnswerBookId",
                        column: x => x.AnswerBookId,
                        principalTable: "AnswerBooks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CoverFields_Users_ConfirmedBy",
                        column: x => x.ConfirmedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProcessingJobs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AnswerBookId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    Engine = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Error = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RequestedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    RequestedBy = table.Column<int>(type: "int", nullable: true),
                    StartedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProcessingJobs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProcessingJobs_AnswerBooks_AnswerBookId",
                        column: x => x.AnswerBookId,
                        principalTable: "AnswerBooks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProcessingJobs_Users_RequestedBy",
                        column: x => x.RequestedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ScannedFiles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BatchId = table.Column<int>(type: "int", nullable: false),
                    AnswerBookId = table.Column<int>(type: "int", nullable: true),
                    Position = table.Column<int>(type: "int", nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    PageCount = table.Column<int>(type: "int", nullable: false),
                    Sha256 = table.Column<string>(type: "char(64)", unicode: false, fixedLength: true, maxLength: 64, nullable: false),
                    StorageKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Error = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    CreatedBy = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    UpdatedBy = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScannedFiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ScannedFiles_AnswerBooks_AnswerBookId",
                        column: x => x.AnswerBookId,
                        principalTable: "AnswerBooks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ScannedFiles_ScanningBatches_BatchId",
                        column: x => x.BatchId,
                        principalTable: "ScanningBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AnswerBookPages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AnswerBookId = table.Column<int>(type: "int", nullable: false),
                    ScannedFileId = table.Column<int>(type: "int", nullable: false),
                    FilePage = table.Column<int>(type: "int", nullable: false),
                    ScanSequence = table.Column<int>(type: "int", nullable: false),
                    DocumentPageNumber = table.Column<int>(type: "int", nullable: true),
                    IsCover = table.Column<bool>(type: "bit", nullable: false),
                    Classification = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    DetectedContent = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Confidence = table.Column<decimal>(type: "decimal(4,3)", precision: 4, scale: 3, nullable: false),
                    InkCoverage = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    Sharpness = table.Column<decimal>(type: "decimal(9,1)", precision: 9, scale: 1, nullable: false),
                    Contrast = table.Column<decimal>(type: "decimal(5,1)", precision: 5, scale: 1, nullable: false),
                    Readability = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    RotationDegrees = table.Column<int>(type: "int", nullable: false),
                    IsDamaged = table.Column<bool>(type: "bit", nullable: false),
                    DuplicateOfPageId = table.Column<int>(type: "int", nullable: true),
                    Fingerprint = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    ThumbnailKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsReviewed = table.Column<bool>(type: "bit", nullable: false),
                    ReviewedBy = table.Column<int>(type: "int", nullable: true),
                    ReviewedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnswerBookPages", x => x.Id);
                    table.CheckConstraint("CK_AnswerBookPages_Rotation", "[RotationDegrees] IN (0, 90, 180, 270)");
                    table.CheckConstraint("CK_AnswerBookPages_Sequence", "[ScanSequence] > 0 AND [FilePage] > 0");
                    table.ForeignKey(
                        name: "FK_AnswerBookPages_AnswerBookPages_DuplicateOfPageId",
                        column: x => x.DuplicateOfPageId,
                        principalTable: "AnswerBookPages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AnswerBookPages_AnswerBooks_AnswerBookId",
                        column: x => x.AnswerBookId,
                        principalTable: "AnswerBooks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AnswerBookPages_ScannedFiles_ScannedFileId",
                        column: x => x.ScannedFileId,
                        principalTable: "ScannedFiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AnswerBookPages_Users_ReviewedBy",
                        column: x => x.ReviewedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PageAnomalies",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AnswerBookId = table.Column<int>(type: "int", nullable: false),
                    PageId = table.Column<int>(type: "int", nullable: true),
                    Type = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    DetectedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    ResolvedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    ResolvedBy = table.Column<int>(type: "int", nullable: true),
                    Resolution = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PageAnomalies", x => x.Id);
                    table.CheckConstraint("CK_PageAnomalies_Resolved", "[Status] <> 'Resolved' OR [ResolvedAt] IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_PageAnomalies_AnswerBookPages_PageId",
                        column: x => x.PageId,
                        principalTable: "AnswerBookPages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PageAnomalies_AnswerBooks_AnswerBookId",
                        column: x => x.AnswerBookId,
                        principalTable: "AnswerBooks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PageAnomalies_Users_ResolvedBy",
                        column: x => x.ResolvedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PageClassifications",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PageId = table.Column<int>(type: "int", nullable: false),
                    AnswerBookId = table.Column<int>(type: "int", nullable: false),
                    OldClassification = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    NewClassification = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Source = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Confidence = table.Column<decimal>(type: "decimal(4,3)", precision: 4, scale: 3, nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    UserId = table.Column<int>(type: "int", nullable: true),
                    OccurredAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PageClassifications", x => x.Id);
                    table.CheckConstraint("CK_PageClassifications_Reason", "[Source] <> 'Person' OR ([UserId] IS NOT NULL AND [Reason] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_PageClassifications_AnswerBookPages_PageId",
                        column: x => x.PageId,
                        principalTable: "AnswerBookPages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PageClassifications_AnswerBooks_AnswerBookId",
                        column: x => x.AnswerBookId,
                        principalTable: "AnswerBooks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PageClassifications_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BookletExceptions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AnswerBookId = table.Column<int>(type: "int", nullable: false),
                    Type = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Severity = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Field = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    PageId = table.Column<int>(type: "int", nullable: true),
                    AnomalyId = table.Column<int>(type: "int", nullable: true),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Expected = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Found = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    RaisedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    ResolvedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    ResolvedBy = table.Column<int>(type: "int", nullable: true),
                    Resolution = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    ResolutionNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookletExceptions", x => x.Id);
                    table.CheckConstraint("CK_BookletExceptions_Reason", "[Resolution] IS NULL OR [Resolution] = 'Corrected' OR ([ResolvedBy] IS NOT NULL AND [ResolutionNote] IS NOT NULL)");
                    table.CheckConstraint("CK_BookletExceptions_Resolved", "[Status] <> 'Resolved' OR ([ResolvedAt] IS NOT NULL AND [Resolution] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_BookletExceptions_AnswerBookPages_PageId",
                        column: x => x.PageId,
                        principalTable: "AnswerBookPages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookletExceptions_AnswerBooks_AnswerBookId",
                        column: x => x.AnswerBookId,
                        principalTable: "AnswerBooks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookletExceptions_PageAnomalies_AnomalyId",
                        column: x => x.AnomalyId,
                        principalTable: "PageAnomalies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookletExceptions_Users_ResolvedBy",
                        column: x => x.ResolvedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "Permissions",
                columns: new[] { "Id", "Code", "Description", "Module", "Name" },
                values: new object[,]
                {
                    { 32, "Scanning.View", "See scanning batches, answer books, their pages and exceptions.", "Answer book scanning", "View scanning" },
                    { 33, "Scanning.Manage", "Create batches, upload scans, correct cover details, enter barcodes and classify pages.", "Answer book scanning", "Scan answer books" },
                    { 34, "AnswerBooks.ResolveExceptions", "Settle warnings on answer books, such as unclear pages or low-confidence values.", "Answer book scanning", "Resolve exceptions" },
                    { 35, "AnswerBooks.ResolveCritical", "Settle candidate, examination, subject, paper and barcode mismatches.", "Answer book scanning", "Resolve critical exceptions" },
                    { 36, "AnswerBooks.Approve", "Approve or reject verified answer books for evaluation. Never one you worked on.", "Answer book scanning", "Approve answer books" },
                    { 37, "BarcodeInventory.Manage", "Import and void the answer-book serial numbers issued for an examination.", "Answer book scanning", "Manage barcode inventory" }
                });

            migrationBuilder.UpdateData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 2,
                column: "Description",
                value: "Manages examinations, candidates, papers and examiner assignments, and approves scanned answer books.");

            migrationBuilder.UpdateData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 3,
                column: "Description",
                value: "Scans answer books, checks what was read and settles warnings.");

            migrationBuilder.InsertData(
                table: "RolePermissions",
                columns: new[] { "PermissionId", "RoleId" },
                values: new object[,]
                {
                    { 32, 1 },
                    { 33, 1 },
                    { 34, 1 },
                    { 35, 1 },
                    { 36, 1 },
                    { 37, 1 },
                    { 32, 2 },
                    { 34, 2 },
                    { 35, 2 },
                    { 36, 2 },
                    { 37, 2 },
                    { 32, 3 },
                    { 33, 3 },
                    { 34, 3 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_AnswerBookBarcodes_AnswerBookId",
                table: "AnswerBookBarcodes",
                column: "AnswerBookId");

            migrationBuilder.CreateIndex(
                name: "IX_AnswerBookBarcodes_Serial",
                table: "AnswerBookBarcodes",
                column: "Serial");

            migrationBuilder.CreateIndex(
                name: "IX_AnswerBookBarcodes_UserId",
                table: "AnswerBookBarcodes",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AnswerBookPages_AnswerBookId_ScanSequence",
                table: "AnswerBookPages",
                columns: new[] { "AnswerBookId", "ScanSequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AnswerBookPages_Classification",
                table: "AnswerBookPages",
                column: "Classification");

            migrationBuilder.CreateIndex(
                name: "IX_AnswerBookPages_DuplicateOfPageId",
                table: "AnswerBookPages",
                column: "DuplicateOfPageId");

            migrationBuilder.CreateIndex(
                name: "IX_AnswerBookPages_ReviewedBy",
                table: "AnswerBookPages",
                column: "ReviewedBy");

            migrationBuilder.CreateIndex(
                name: "IX_AnswerBookPages_ScannedFileId",
                table: "AnswerBookPages",
                column: "ScannedFileId");

            migrationBuilder.CreateIndex(
                name: "IX_AnswerBooks_ApprovedBy",
                table: "AnswerBooks",
                column: "ApprovedBy");

            migrationBuilder.CreateIndex(
                name: "IX_AnswerBooks_BarcodeInventoryId",
                table: "AnswerBooks",
                column: "BarcodeInventoryId",
                unique: true,
                filter: "[BarcodeInventoryId] IS NOT NULL AND [Status] <> 'Rejected'");

            migrationBuilder.CreateIndex(
                name: "IX_AnswerBooks_BatchId_Status",
                table: "AnswerBooks",
                columns: new[] { "BatchId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_AnswerBooks_CandidateId",
                table: "AnswerBooks",
                column: "CandidateId");

            migrationBuilder.CreateIndex(
                name: "IX_AnswerBooks_Code",
                table: "AnswerBooks",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AnswerBooks_ExaminationId_Status",
                table: "AnswerBooks",
                columns: new[] { "ExaminationId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_AnswerBooks_IsActive",
                table: "AnswerBooks",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_AnswerBooks_PaperId",
                table: "AnswerBooks",
                column: "PaperId");

            migrationBuilder.CreateIndex(
                name: "IX_AnswerBooks_PaperVersionId",
                table: "AnswerBooks",
                column: "PaperVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_AnswerBooks_RegistrationId",
                table: "AnswerBooks",
                column: "RegistrationId");

            migrationBuilder.CreateIndex(
                name: "IX_AnswerBooks_RegistrationSubjectId",
                table: "AnswerBooks",
                column: "RegistrationSubjectId",
                unique: true,
                filter: "[RegistrationSubjectId] IS NOT NULL AND [Status] <> 'Rejected'");

            migrationBuilder.CreateIndex(
                name: "IX_AnswerBooks_RejectedBy",
                table: "AnswerBooks",
                column: "RejectedBy");

            migrationBuilder.CreateIndex(
                name: "IX_AnswerBooks_RollNumber",
                table: "AnswerBooks",
                column: "RollNumber");

            migrationBuilder.CreateIndex(
                name: "IX_BarcodeInventory_ExaminationId_Status",
                table: "BarcodeInventory",
                columns: new[] { "ExaminationId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_BarcodeInventory_IsActive",
                table: "BarcodeInventory",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_BarcodeInventory_Serial",
                table: "BarcodeInventory",
                column: "Serial",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BookletApprovalRecords_AnswerBookId",
                table: "BookletApprovalRecords",
                column: "AnswerBookId");

            migrationBuilder.CreateIndex(
                name: "IX_BookletApprovalRecords_DecidedBy",
                table: "BookletApprovalRecords",
                column: "DecidedBy");

            migrationBuilder.CreateIndex(
                name: "IX_BookletExceptions_AnomalyId",
                table: "BookletExceptions",
                column: "AnomalyId");

            migrationBuilder.CreateIndex(
                name: "IX_BookletExceptions_AnswerBookId_Status",
                table: "BookletExceptions",
                columns: new[] { "AnswerBookId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_BookletExceptions_PageId",
                table: "BookletExceptions",
                column: "PageId");

            migrationBuilder.CreateIndex(
                name: "IX_BookletExceptions_ResolvedBy",
                table: "BookletExceptions",
                column: "ResolvedBy");

            migrationBuilder.CreateIndex(
                name: "IX_BookletExceptions_Status_Severity_Type",
                table: "BookletExceptions",
                columns: new[] { "Status", "Severity", "Type" });

            migrationBuilder.CreateIndex(
                name: "IX_BookletVerificationRecords_AnswerBookId_Id",
                table: "BookletVerificationRecords",
                columns: new[] { "AnswerBookId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_BookletVerificationRecords_RequestedBy",
                table: "BookletVerificationRecords",
                column: "RequestedBy");

            migrationBuilder.CreateIndex(
                name: "IX_CoverExtractions_AnswerBookId",
                table: "CoverExtractions",
                column: "AnswerBookId");

            migrationBuilder.CreateIndex(
                name: "IX_CoverFieldCorrections_AnswerBookId_Field",
                table: "CoverFieldCorrections",
                columns: new[] { "AnswerBookId", "Field" });

            migrationBuilder.CreateIndex(
                name: "IX_CoverFieldCorrections_UserId",
                table: "CoverFieldCorrections",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_CoverFields_AnswerBookId_Field",
                table: "CoverFields",
                columns: new[] { "AnswerBookId", "Field" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CoverFields_ConfirmedBy",
                table: "CoverFields",
                column: "ConfirmedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PageAnomalies_AnswerBookId_Status",
                table: "PageAnomalies",
                columns: new[] { "AnswerBookId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_PageAnomalies_PageId",
                table: "PageAnomalies",
                column: "PageId");

            migrationBuilder.CreateIndex(
                name: "IX_PageAnomalies_ResolvedBy",
                table: "PageAnomalies",
                column: "ResolvedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PageClassifications_AnswerBookId",
                table: "PageClassifications",
                column: "AnswerBookId");

            migrationBuilder.CreateIndex(
                name: "IX_PageClassifications_PageId",
                table: "PageClassifications",
                column: "PageId");

            migrationBuilder.CreateIndex(
                name: "IX_PageClassifications_UserId",
                table: "PageClassifications",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_ProcessingJobs_AnswerBookId",
                table: "ProcessingJobs",
                column: "AnswerBookId");

            migrationBuilder.CreateIndex(
                name: "IX_ProcessingJobs_RequestedBy",
                table: "ProcessingJobs",
                column: "RequestedBy");

            migrationBuilder.CreateIndex(
                name: "IX_ProcessingJobs_Status",
                table: "ProcessingJobs",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_ScannedFiles_AnswerBookId",
                table: "ScannedFiles",
                column: "AnswerBookId");

            migrationBuilder.CreateIndex(
                name: "IX_ScannedFiles_BatchId_Status",
                table: "ScannedFiles",
                columns: new[] { "BatchId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_ScannedFiles_IsActive",
                table: "ScannedFiles",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_ScannedFiles_Sha256",
                table: "ScannedFiles",
                column: "Sha256",
                unique: true,
                filter: "[Status] <> 'Removed'");

            migrationBuilder.CreateIndex(
                name: "IX_ScanningBatches_BatchNumber",
                table: "ScanningBatches",
                column: "BatchNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ScanningBatches_ClosedBy",
                table: "ScanningBatches",
                column: "ClosedBy");

            migrationBuilder.CreateIndex(
                name: "IX_ScanningBatches_ExaminationId_Status",
                table: "ScanningBatches",
                columns: new[] { "ExaminationId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_ScanningBatches_IsActive",
                table: "ScanningBatches",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_ScanningBatches_OperatorId",
                table: "ScanningBatches",
                column: "OperatorId");

            migrationBuilder.CreateIndex(
                name: "IX_ScanningBatches_PaperId",
                table: "ScanningBatches",
                column: "PaperId");

            migrationBuilder.CreateIndex(
                name: "IX_ScanningBatches_TechnologyId",
                table: "ScanningBatches",
                column: "TechnologyId");

            // History is append-only, enforced by the database as well.
            migrationBuilder.Sql("""
                EXEC(N'CREATE TRIGGER [dbo].[TR_AnswerBookBarcodes_Immutable] ON [dbo].[AnswerBookBarcodes] AFTER UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
                    THROW 51000, ''The barcode history of an answer book cannot be changed or deleted.'', 1;
                END');
                """);
            migrationBuilder.Sql("""
                EXEC(N'CREATE TRIGGER [dbo].[TR_CoverFieldCorrections_Immutable] ON [dbo].[CoverFieldCorrections] AFTER UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
                    THROW 51000, ''The history of cover values cannot be changed or deleted.'', 1;
                END');
                """);
            migrationBuilder.Sql("""
                EXEC(N'CREATE TRIGGER [dbo].[TR_PageClassifications_Immutable] ON [dbo].[PageClassifications] AFTER UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
                    THROW 51000, ''The history of page classifications cannot be changed or deleted.'', 1;
                END');
                """);
            migrationBuilder.Sql("""
                EXEC(N'CREATE TRIGGER [dbo].[TR_BookletApprovalRecords_Immutable] ON [dbo].[BookletApprovalRecords] AFTER UPDATE, DELETE AS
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
                name: "AnswerBookBarcodes");

            migrationBuilder.DropTable(
                name: "BookletApprovalRecords");

            migrationBuilder.DropTable(
                name: "BookletExceptions");

            migrationBuilder.DropTable(
                name: "BookletVerificationRecords");

            migrationBuilder.DropTable(
                name: "CoverExtractions");

            migrationBuilder.DropTable(
                name: "CoverFieldCorrections");

            migrationBuilder.DropTable(
                name: "CoverFields");

            migrationBuilder.DropTable(
                name: "PageClassifications");

            migrationBuilder.DropTable(
                name: "ProcessingJobs");

            migrationBuilder.DropTable(
                name: "PageAnomalies");

            migrationBuilder.DropTable(
                name: "AnswerBookPages");

            migrationBuilder.DropTable(
                name: "ScannedFiles");

            migrationBuilder.DropTable(
                name: "AnswerBooks");

            migrationBuilder.DropTable(
                name: "BarcodeInventory");

            migrationBuilder.DropTable(
                name: "ScanningBatches");

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 32, 1 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 33, 1 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 34, 1 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 35, 1 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 36, 1 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 37, 1 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 32, 2 });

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
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 32);

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 33);

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 34);

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 35);

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 36);

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 37);

            migrationBuilder.UpdateData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 2,
                column: "Description",
                value: "Manages examinations, candidates, papers and examiner assignments.");

            migrationBuilder.UpdateData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 3,
                column: "Description",
                value: "Scans and verifies physical answer books.");
        }
    }
}
