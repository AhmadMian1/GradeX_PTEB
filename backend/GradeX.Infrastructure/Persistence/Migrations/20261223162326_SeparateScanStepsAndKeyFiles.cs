using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GradeX.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SeparateScanStepsAndKeyFiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ScannedFiles_Sha256",
                table: "ScannedFiles");

            migrationBuilder.AddColumn<int>(
                name: "FromPage",
                table: "ScannedFiles",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<string>(
                name: "Kind",
                table: "ScannedFiles",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Book");

            migrationBuilder.AddColumn<string>(
                name: "PageBarcode",
                table: "ScannedFiles",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PageNumber",
                table: "ScannedFiles",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SourceFileId",
                table: "ScannedFiles",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AnswerKeyFiles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AnswerKeyId = table.Column<int>(type: "int", nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    PageCount = table.Column<int>(type: "int", nullable: false),
                    Sha256 = table.Column<string>(type: "char(64)", unicode: false, fixedLength: true, maxLength: 64, nullable: false),
                    StorageKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Error = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Engine = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    MeanConfidence = table.Column<decimal>(type: "decimal(4,3)", precision: 4, scale: 3, nullable: true),
                    ReadAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    CreatedBy = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    UpdatedBy = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnswerKeyFiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AnswerKeyFiles_AnswerKeys_AnswerKeyId",
                        column: x => x.AnswerKeyId,
                        principalTable: "AnswerKeys",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AnswerKeySuggestions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FileId = table.Column<int>(type: "int", nullable: false),
                    QuestionId = table.Column<int>(type: "int", nullable: false),
                    Text = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: false),
                    NumericalAnswer = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: true),
                    Unit = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Confidence = table.Column<decimal>(type: "decimal(4,3)", precision: 4, scale: 3, nullable: false),
                    Page = table.Column<int>(type: "int", nullable: true),
                    Note = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    UsedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    UsedBy = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnswerKeySuggestions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AnswerKeySuggestions_AnswerKeyFiles_FileId",
                        column: x => x.FileId,
                        principalTable: "AnswerKeyFiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AnswerKeySuggestions_Questions_QuestionId",
                        column: x => x.QuestionId,
                        principalTable: "Questions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AnswerKeySuggestions_Users_UsedBy",
                        column: x => x.UsedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ScannedFiles_Sha256_Kind_FromPage",
                table: "ScannedFiles",
                columns: new[] { "Sha256", "Kind", "FromPage" },
                unique: true,
                filter: "[Status] <> 'Removed'");

            migrationBuilder.CreateIndex(
                name: "IX_ScannedFiles_SourceFileId",
                table: "ScannedFiles",
                column: "SourceFileId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ScannedFiles_Pages",
                table: "ScannedFiles",
                sql: "[FromPage] >= 1 AND [PageCount] >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_AnswerKeyFiles_AnswerKeyId_Sha256",
                table: "AnswerKeyFiles",
                columns: new[] { "AnswerKeyId", "Sha256" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AnswerKeyFiles_IsActive",
                table: "AnswerKeyFiles",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_AnswerKeyFiles_Status",
                table: "AnswerKeyFiles",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_AnswerKeySuggestions_FileId_QuestionId",
                table: "AnswerKeySuggestions",
                columns: new[] { "FileId", "QuestionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AnswerKeySuggestions_QuestionId",
                table: "AnswerKeySuggestions",
                column: "QuestionId");

            migrationBuilder.CreateIndex(
                name: "IX_AnswerKeySuggestions_UsedBy",
                table: "AnswerKeySuggestions",
                column: "UsedBy");

            migrationBuilder.AddForeignKey(
                name: "FK_ScannedFiles_ScannedFiles_SourceFileId",
                table: "ScannedFiles",
                column: "SourceFileId",
                principalTable: "ScannedFiles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ScannedFiles_ScannedFiles_SourceFileId",
                table: "ScannedFiles");

            migrationBuilder.DropTable(
                name: "AnswerKeySuggestions");

            migrationBuilder.DropTable(
                name: "AnswerKeyFiles");

            migrationBuilder.DropIndex(
                name: "IX_ScannedFiles_Sha256_Kind_FromPage",
                table: "ScannedFiles");

            migrationBuilder.DropIndex(
                name: "IX_ScannedFiles_SourceFileId",
                table: "ScannedFiles");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ScannedFiles_Pages",
                table: "ScannedFiles");

            migrationBuilder.DropColumn(
                name: "FromPage",
                table: "ScannedFiles");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "ScannedFiles");

            migrationBuilder.DropColumn(
                name: "PageBarcode",
                table: "ScannedFiles");

            migrationBuilder.DropColumn(
                name: "PageNumber",
                table: "ScannedFiles");

            migrationBuilder.DropColumn(
                name: "SourceFileId",
                table: "ScannedFiles");

            migrationBuilder.CreateIndex(
                name: "IX_ScannedFiles_Sha256",
                table: "ScannedFiles",
                column: "Sha256",
                unique: true,
                filter: "[Status] <> 'Removed'");
        }
    }
}
