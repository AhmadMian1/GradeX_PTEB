using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace GradeX.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ExamAdminPermissionsAndFrontPages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_RolePermissions_SuperAdminOnly",
                table: "RolePermissions");

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "Users",
                type: "datetime2(3)",
                precision: 3,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DeletedBy",
                table: "Users",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "FrontPageScans",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Number = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    Sha256 = table.Column<string>(type: "char(64)", unicode: false, fixedLength: true, maxLength: 64, nullable: false),
                    StorageKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Engine = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ReadError = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ReadMilliseconds = table.Column<int>(type: "int", nullable: false),
                    Barcode = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    SerialNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    RollNumber = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    SubjectCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    SameRollAndSubjectAccepted = table.Column<bool>(type: "bit", nullable: false),
                    SavedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    SavedBy = table.Column<int>(type: "int", nullable: true),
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
                    table.PrimaryKey("PK_FrontPageScans", x => x.Id);
                    table.CheckConstraint("CK_FrontPageScans_Cancelled", "[Status] <> 'Cancelled' OR [CancelledAt] IS NOT NULL");
                    table.CheckConstraint("CK_FrontPageScans_Saved", "[Status] <> 'Saved' OR ([SavedAt] IS NOT NULL AND [RollNumber] IS NOT NULL AND ([Barcode] IS NOT NULL OR [SerialNumber] IS NOT NULL))");
                    table.ForeignKey(
                        name: "FK_FrontPageScans_Users_CancelledBy",
                        column: x => x.CancelledBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FrontPageScans_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FrontPageScans_Users_SavedBy",
                        column: x => x.SavedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UserPermissions",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "int", nullable: false),
                    PermissionId = table.Column<int>(type: "int", nullable: false),
                    GrantedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    GrantedBy = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserPermissions", x => new { x.UserId, x.PermissionId });
                    table.CheckConstraint("CK_UserPermissions_NeverSuperAdminOnly", "[PermissionId] NOT IN (3, 22, 25, 28, 36, 42, 47, 48)");
                    table.ForeignKey(
                        name: "FK_UserPermissions_Permissions_PermissionId",
                        column: x => x.PermissionId,
                        principalTable: "Permissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserPermissions_Users_GrantedBy",
                        column: x => x.GrantedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserPermissions_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FrontPageFieldValues",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FrontPageScanId = table.Column<int>(type: "int", nullable: false),
                    Field = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ExtractedValue = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Confidence = table.Column<double>(type: "float", nullable: false),
                    State = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Evidence = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Value = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Corrected = table.Column<bool>(type: "bit", nullable: false),
                    Checked = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FrontPageFieldValues", x => x.Id);
                    table.CheckConstraint("CK_FrontPageFieldValues_Confidence", "[Confidence] >= 0 AND [Confidence] <= 1");
                    table.ForeignKey(
                        name: "FK_FrontPageFieldValues_FrontPageScans_FrontPageScanId",
                        column: x => x.FrontPageScanId,
                        principalTable: "FrontPageScans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "Permissions",
                columns: new[] { "Id", "Code", "Description", "Module", "Name" },
                values: new object[,]
                {
                    { 45, "FrontPages.View", "See scanned answer-sheet front pages, their images and the details saved from them.", "Front page scanning", "View front pages" },
                    { 46, "FrontPages.Scan", "Upload a front-page image, correct the details read from it, and confirm and save it.", "Front page scanning", "Scan front pages" },
                    { 47, "Users.ManagePermissions", "Decide which modules and operations each Exam Admin may use.", "Users", "Choose Exam Admin permissions" },
                    { 48, "Users.Delete", "Delete an account that has never done any work. Accounts with work can only be deactivated.", "Users", "Delete users" }
                });

            migrationBuilder.UpdateData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 2,
                column: "Description",
                value: "Does the examination work a Super Admin allows: front pages, papers, answer keys, rubrics, scanning, AI evaluation and checking marks. A Super Admin approves.");

            migrationBuilder.InsertData(
                table: "RolePermissions",
                columns: new[] { "PermissionId", "RoleId" },
                values: new object[,]
                {
                    { 45, 1 },
                    { 46, 1 },
                    { 47, 1 },
                    { 48, 1 },
                    { 45, 2 },
                    { 46, 2 }
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_RolePermissions_SuperAdminOnly",
                table: "RolePermissions",
                sql: "[RoleId] = 1 OR [PermissionId] NOT IN (3, 22, 25, 28, 36, 42, 47, 48)");

            migrationBuilder.CreateIndex(
                name: "IX_FrontPageFieldValues_FrontPageScanId_Field",
                table: "FrontPageFieldValues",
                columns: new[] { "FrontPageScanId", "Field" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FrontPageScans_CancelledBy",
                table: "FrontPageScans",
                column: "CancelledBy");

            migrationBuilder.CreateIndex(
                name: "IX_FrontPageScans_CreatedBy",
                table: "FrontPageScans",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_FrontPageScans_IsActive",
                table: "FrontPageScans",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_FrontPageScans_Number",
                table: "FrontPageScans",
                column: "Number",
                unique: true,
                filter: "[Number] <> ''");

            migrationBuilder.CreateIndex(
                name: "IX_FrontPageScans_RollNumber_SubjectCode",
                table: "FrontPageScans",
                columns: new[] { "RollNumber", "SubjectCode" });

            migrationBuilder.CreateIndex(
                name: "IX_FrontPageScans_SavedBy",
                table: "FrontPageScans",
                column: "SavedBy");

            migrationBuilder.CreateIndex(
                name: "IX_FrontPageScans_Status_CreatedAt",
                table: "FrontPageScans",
                columns: new[] { "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "UX_FrontPageScans_OpenImage",
                table: "FrontPageScans",
                column: "Sha256",
                unique: true,
                filter: "[Status] <> 'Cancelled'");

            migrationBuilder.CreateIndex(
                name: "UX_FrontPageScans_SavedBarcode",
                table: "FrontPageScans",
                column: "Barcode",
                unique: true,
                filter: "[Status] = 'Saved' AND [Barcode] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_FrontPageScans_SavedSerial",
                table: "FrontPageScans",
                column: "SerialNumber",
                unique: true,
                filter: "[Status] = 'Saved' AND [SerialNumber] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_UserPermissions_GrantedBy",
                table: "UserPermissions",
                column: "GrantedBy");

            migrationBuilder.CreateIndex(
                name: "IX_UserPermissions_PermissionId",
                table: "UserPermissions",
                column: "PermissionId");

            // Exam Admins who exist now keep everything the Exam Admin role gives them; only new Exam Admins start with
            // front-page scanning alone (user decision, 2026-12-30).
            migrationBuilder.Sql("""
                INSERT INTO [UserPermissions] ([UserId], [PermissionId], [GrantedAt], [GrantedBy])
                SELECT ur.[UserId], rp.[PermissionId], SYSUTCDATETIME(), NULL
                FROM [UserRoles] ur
                JOIN [RolePermissions] rp ON rp.[RoleId] = ur.[RoleId]
                JOIN [Users] u ON u.[Id] = ur.[UserId]
                WHERE ur.[RoleId] = 2 AND u.[DeletedAt] IS NULL AND rp.[PermissionId] NOT IN (3, 22, 25, 28, 36, 42, 47, 48);
                """);

            // A saved front page is final: the database refuses changes made behind the application's back.
            migrationBuilder.Sql("""
                EXEC(N'CREATE TRIGGER [dbo].[TR_FrontPageScans_Locked] ON [dbo].[FrontPageScans] AFTER UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF NOT EXISTS (SELECT 1 FROM deleted WHERE [Status] = ''Saved'') RETURN;
                    THROW 51000, ''A saved front page cannot be changed or deleted.'', 1;
                END');
                """);
            migrationBuilder.Sql("""
                EXEC(N'CREATE TRIGGER [dbo].[TR_FrontPageFieldValues_Locked] ON [dbo].[FrontPageFieldValues] AFTER UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF NOT EXISTS (SELECT 1 FROM deleted d JOIN [dbo].[FrontPageScans] s ON s.[Id] = d.[FrontPageScanId] WHERE s.[Status] = ''Saved'') RETURN;
                    THROW 51000, ''The details of a saved front page cannot be changed or deleted.'', 1;
                END');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FrontPageFieldValues");

            migrationBuilder.DropTable(
                name: "UserPermissions");

            migrationBuilder.DropTable(
                name: "FrontPageScans");

            migrationBuilder.DropCheckConstraint(
                name: "CK_RolePermissions_SuperAdminOnly",
                table: "RolePermissions");

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 45, 1 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 46, 1 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 47, 1 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 48, 1 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 45, 2 });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 46, 2 });

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 45);

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 46);

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 47);

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 48);

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "DeletedBy",
                table: "Users");

            migrationBuilder.UpdateData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 2,
                column: "Description",
                value: "Does all examination work and checking: papers, answer keys, rubrics, scanning, AI evaluation and checking marks. A Super Admin approves.");

            migrationBuilder.AddCheckConstraint(
                name: "CK_RolePermissions_SuperAdminOnly",
                table: "RolePermissions",
                sql: "[RoleId] = 1 OR [PermissionId] NOT IN (3, 22, 25, 28, 36, 42)");
        }
    }
}
