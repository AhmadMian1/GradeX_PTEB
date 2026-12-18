using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GradeX.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ExaminationPaperScanning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Questions_Marks",
                table: "Questions");

            migrationBuilder.AddColumn<bool>(
                name: "AllowsPartial",
                table: "RubricPoints",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Evidence",
                table: "RubricPoints",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ZeroMarkConditions",
                table: "RubricItems",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Confidence",
                table: "Questions",
                type: "decimal(4,3)",
                precision: 4,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewReason",
                table: "Questions",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SourcePage",
                table: "Questions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DurationMinutes",
                table: "PaperVersions",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "SourceUploadId",
                table: "PaperVersions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "StructureConfirmedAt",
                table: "PaperVersions",
                type: "datetime2(3)",
                precision: 3,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "StructureConfirmedBy",
                table: "PaperVersions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Centre",
                table: "OfficialRollNumbers",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SubjectCodes",
                table: "OfficialRollNumbers",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<string>(
                name: "Instructions",
                table: "MarkingRubrics",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Board",
                table: "Examinations",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Centres",
                table: "Examinations",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<string>(
                name: "Programme",
                table: "Examinations",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PartialMarks",
                table: "AnswerKeyItems",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PaperUploads",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FileName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    PageCount = table.Column<int>(type: "int", nullable: false),
                    Sha256 = table.Column<string>(type: "char(64)", unicode: false, fixedLength: true, maxLength: 64, nullable: false),
                    StorageKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Error = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PaperId = table.Column<int>(type: "int", nullable: true),
                    VerifiedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    VerifiedBy = table.Column<int>(type: "int", nullable: true),
                    FieldsUpdatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    CreatedBy = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    UpdatedBy = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaperUploads", x => x.Id);
                    table.CheckConstraint("CK_PaperUploads_Verified", "[Status] <> 'Verified' OR ([VerifiedAt] IS NOT NULL AND [VerifiedBy] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_PaperUploads_Papers_PaperId",
                        column: x => x.PaperId,
                        principalTable: "Papers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PaperExtractions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PaperUploadId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Engine = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Error = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RequestedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    RequestedBy = table.Column<int>(type: "int", nullable: true),
                    StartedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    MeanConfidence = table.Column<decimal>(type: "decimal(4,3)", precision: 4, scale: 3, nullable: true),
                    Text = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaperExtractions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PaperExtractions_PaperUploads_PaperUploadId",
                        column: x => x.PaperUploadId,
                        principalTable: "PaperUploads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PaperFieldChanges",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PaperUploadId = table.Column<int>(type: "int", nullable: false),
                    Field = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Type = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    OldValue = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    NewValue = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    Confidence = table.Column<decimal>(type: "decimal(4,3)", precision: 4, scale: 3, nullable: true),
                    UserId = table.Column<int>(type: "int", nullable: true),
                    OccurredAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaperFieldChanges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PaperFieldChanges_PaperUploads_PaperUploadId",
                        column: x => x.PaperUploadId,
                        principalTable: "PaperUploads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaperFieldChanges_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PaperUploadFields",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PaperUploadId = table.Column<int>(type: "int", nullable: false),
                    Field = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Value = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    ExtractedValue = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    Confidence = table.Column<decimal>(type: "decimal(4,3)", precision: 4, scale: 3, nullable: true),
                    Page = table.Column<int>(type: "int", nullable: true),
                    Evidence = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsConfirmed = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaperUploadFields", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PaperUploadFields_PaperUploads_PaperUploadId",
                        column: x => x.PaperUploadId,
                        principalTable: "PaperUploads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "RolePermissions",
                columns: new[] { "PermissionId", "RoleId" },
                values: new object[] { 28, 5 });

            migrationBuilder.UpdateData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 5,
                column: "Description",
                value: "Approves marking rubrics, and reviews and moderates examiner marks.");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Questions_Marks",
                table: "Questions",
                sql: "[MaximumMarks] >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_PaperVersions_SourceUploadId",
                table: "PaperVersions",
                column: "SourceUploadId");

            // Durations move from the paper to each version; approved structures predate confirmation, so their approval stands for it.
            migrationBuilder.Sql("""
                EXEC(N'UPDATE v SET v.[DurationMinutes] = p.[DurationMinutes] FROM [PaperVersions] v JOIN [Papers] p ON p.[Id] = v.[PaperId] WHERE v.[DurationMinutes] = 0;
                UPDATE [PaperVersions] SET [StructureConfirmedAt] = [ApprovedAt], [StructureConfirmedBy] = [ApprovedBy] WHERE [Status] IN (N''Approved'', N''Superseded'') AND [StructureConfirmedAt] IS NULL;
                UPDATE [Examinations] SET [Board] = N''PBTE Lahore'' WHERE [Board] IS NULL;');
                """);

            migrationBuilder.Sql("""
                EXEC(N'CREATE TRIGGER [dbo].[TR_PaperFieldChanges_Immutable] ON [dbo].[PaperFieldChanges] AFTER UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
                    THROW 51000, ''The history of extracted values cannot be changed or deleted.'', 1;
                END');
                """);

            migrationBuilder.AddCheckConstraint(
                name: "CK_PaperVersions_Duration",
                table: "PaperVersions",
                sql: "[DurationMinutes] > 0");

            migrationBuilder.CreateIndex(
                name: "IX_PaperExtractions_PaperUploadId",
                table: "PaperExtractions",
                column: "PaperUploadId");

            migrationBuilder.CreateIndex(
                name: "IX_PaperExtractions_Status",
                table: "PaperExtractions",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_PaperFieldChanges_PaperUploadId",
                table: "PaperFieldChanges",
                column: "PaperUploadId");

            migrationBuilder.CreateIndex(
                name: "IX_PaperFieldChanges_UserId",
                table: "PaperFieldChanges",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_PaperUploadFields_PaperUploadId_Field",
                table: "PaperUploadFields",
                columns: new[] { "PaperUploadId", "Field" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaperUploads_IsActive",
                table: "PaperUploads",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_PaperUploads_PaperId",
                table: "PaperUploads",
                column: "PaperId");

            migrationBuilder.CreateIndex(
                name: "IX_PaperUploads_Sha256",
                table: "PaperUploads",
                column: "Sha256");

            migrationBuilder.CreateIndex(
                name: "IX_PaperUploads_Status",
                table: "PaperUploads",
                column: "Status");

            migrationBuilder.AddForeignKey(
                name: "FK_PaperVersions_PaperUploads_SourceUploadId",
                table: "PaperVersions",
                column: "SourceUploadId",
                principalTable: "PaperUploads",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [dbo].[TR_PaperFieldChanges_Immutable];");
            migrationBuilder.DropForeignKey(
                name: "FK_PaperVersions_PaperUploads_SourceUploadId",
                table: "PaperVersions");

            migrationBuilder.DropTable(
                name: "PaperExtractions");

            migrationBuilder.DropTable(
                name: "PaperFieldChanges");

            migrationBuilder.DropTable(
                name: "PaperUploadFields");

            migrationBuilder.DropTable(
                name: "PaperUploads");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Questions_Marks",
                table: "Questions");

            migrationBuilder.DropIndex(
                name: "IX_PaperVersions_SourceUploadId",
                table: "PaperVersions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PaperVersions_Duration",
                table: "PaperVersions");

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 28, 5 });

            migrationBuilder.DropColumn(
                name: "AllowsPartial",
                table: "RubricPoints");

            migrationBuilder.DropColumn(
                name: "Evidence",
                table: "RubricPoints");

            migrationBuilder.DropColumn(
                name: "ZeroMarkConditions",
                table: "RubricItems");

            migrationBuilder.DropColumn(
                name: "Confidence",
                table: "Questions");

            migrationBuilder.DropColumn(
                name: "ReviewReason",
                table: "Questions");

            migrationBuilder.DropColumn(
                name: "SourcePage",
                table: "Questions");

            migrationBuilder.DropColumn(
                name: "DurationMinutes",
                table: "PaperVersions");

            migrationBuilder.DropColumn(
                name: "SourceUploadId",
                table: "PaperVersions");

            migrationBuilder.DropColumn(
                name: "StructureConfirmedAt",
                table: "PaperVersions");

            migrationBuilder.DropColumn(
                name: "StructureConfirmedBy",
                table: "PaperVersions");

            migrationBuilder.DropColumn(
                name: "Centre",
                table: "OfficialRollNumbers");

            migrationBuilder.DropColumn(
                name: "SubjectCodes",
                table: "OfficialRollNumbers");

            migrationBuilder.DropColumn(
                name: "Instructions",
                table: "MarkingRubrics");

            migrationBuilder.DropColumn(
                name: "Board",
                table: "Examinations");

            migrationBuilder.DropColumn(
                name: "Centres",
                table: "Examinations");

            migrationBuilder.DropColumn(
                name: "Programme",
                table: "Examinations");

            migrationBuilder.DropColumn(
                name: "PartialMarks",
                table: "AnswerKeyItems");

            migrationBuilder.UpdateData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 5,
                column: "Description",
                value: "Reviews and moderates examiner marks.");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Questions_Marks",
                table: "Questions",
                sql: "[MaximumMarks] > 0");
        }
    }
}
