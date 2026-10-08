using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudentAdvisory.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class NotesAndSchoolRegistryImport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AdvisorNotes_StudentId",
                table: "AdvisorNotes");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastSyncedFromRegistryAt",
                table: "Students",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Type",
                table: "AdvisorNotes",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DeletedAt",
                table: "AdvisorNotes",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "AdvisorNotes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Subject",
                table: "AdvisorNotes",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "AdvisorNotes",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.CreateTable(
                name: "StudentImports",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Source = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    RequestedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ReadyAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CommitRequestedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    CommitRequestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    FailureReason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    TotalRows = table.Column<int>(type: "integer", nullable: false),
                    ProcessedRows = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentImports", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StudentImports_Users_CommitRequestedByUserId",
                        column: x => x.CommitRequestedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StudentImports_Users_RequestedByUserId",
                        column: x => x.RequestedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StudentImportRows",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ImportId = table.Column<Guid>(type: "uuid", nullable: false),
                    RowNumber = table.Column<int>(type: "integer", nullable: false),
                    StudentNumber = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    FullName = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    Action = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Outcome = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Payload = table.Column<string>(type: "text", nullable: true),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: true),
                    Messages = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentImportRows", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StudentImportRows_StudentImports_ImportId",
                        column: x => x.ImportId,
                        principalTable: "StudentImports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AdvisorNotes_StudentId_MeetingDate",
                table: "AdvisorNotes",
                columns: new[] { "StudentId", "MeetingDate" },
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_StudentImportRows_ImportId_Outcome",
                table: "StudentImportRows",
                columns: new[] { "ImportId", "Outcome" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentImportRows_ImportId_RowNumber",
                table: "StudentImportRows",
                columns: new[] { "ImportId", "RowNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentImports_CommitRequestedByUserId",
                table: "StudentImports",
                column: "CommitRequestedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentImports_RequestedByUserId",
                table: "StudentImports",
                column: "RequestedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentImports_Status_RequestedAt",
                table: "StudentImports",
                columns: new[] { "Status", "RequestedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StudentImportRows");

            migrationBuilder.DropTable(
                name: "StudentImports");

            migrationBuilder.DropIndex(
                name: "IX_AdvisorNotes_StudentId_MeetingDate",
                table: "AdvisorNotes");

            migrationBuilder.DropColumn(
                name: "LastSyncedFromRegistryAt",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "AdvisorNotes");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "AdvisorNotes");

            migrationBuilder.DropColumn(
                name: "Subject",
                table: "AdvisorNotes");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "AdvisorNotes");

            migrationBuilder.AlterColumn<string>(
                name: "Type",
                table: "AdvisorNotes",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(40)",
                oldMaxLength: 40);

            migrationBuilder.CreateIndex(
                name: "IX_AdvisorNotes_StudentId",
                table: "AdvisorNotes",
                column: "StudentId");
        }
    }
}
