using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudentAdvisory.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Trash : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AccountWasActive",
                table: "Students",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DeletedAt",
                table: "Students",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DeletedByUserId",
                table: "Students",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeletionReason",
                table: "Students",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "AccountWasActive",
                table: "Advisors",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DeletedAt",
                table: "Advisors",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DeletedByUserId",
                table: "Advisors",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeletionReason",
                table: "Advisors",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Students_DeletedAt",
                table: "Students",
                column: "DeletedAt");

            migrationBuilder.CreateIndex(
                name: "IX_Students_DeletedByUserId",
                table: "Students",
                column: "DeletedByUserId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Students_Trash",
                table: "Students",
                sql: "(\"DeletedAt\" IS NULL AND \"DeletedByUserId\" IS NULL AND \"DeletionReason\" IS NULL AND \"AccountWasActive\" IS NULL) OR (\"DeletedAt\" IS NOT NULL AND \"DeletionReason\" IS NOT NULL AND \"AccountWasActive\" IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_Advisors_DeletedAt",
                table: "Advisors",
                column: "DeletedAt");

            migrationBuilder.CreateIndex(
                name: "IX_Advisors_DeletedByUserId",
                table: "Advisors",
                column: "DeletedByUserId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Advisors_Trash",
                table: "Advisors",
                sql: "(\"DeletedAt\" IS NULL AND \"DeletedByUserId\" IS NULL AND \"DeletionReason\" IS NULL AND \"AccountWasActive\" IS NULL) OR (\"DeletedAt\" IS NOT NULL AND \"DeletionReason\" IS NOT NULL AND \"AccountWasActive\" IS NOT NULL)");

            migrationBuilder.AddForeignKey(
                name: "FK_Advisors_Users_DeletedByUserId",
                table: "Advisors",
                column: "DeletedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Students_Users_DeletedByUserId",
                table: "Students",
                column: "DeletedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Advisors_Users_DeletedByUserId",
                table: "Advisors");

            migrationBuilder.DropForeignKey(
                name: "FK_Students_Users_DeletedByUserId",
                table: "Students");

            migrationBuilder.DropIndex(
                name: "IX_Students_DeletedAt",
                table: "Students");

            migrationBuilder.DropIndex(
                name: "IX_Students_DeletedByUserId",
                table: "Students");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Students_Trash",
                table: "Students");

            migrationBuilder.DropIndex(
                name: "IX_Advisors_DeletedAt",
                table: "Advisors");

            migrationBuilder.DropIndex(
                name: "IX_Advisors_DeletedByUserId",
                table: "Advisors");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Advisors_Trash",
                table: "Advisors");

            migrationBuilder.DropColumn(
                name: "AccountWasActive",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "DeletedByUserId",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "DeletionReason",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "AccountWasActive",
                table: "Advisors");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "Advisors");

            migrationBuilder.DropColumn(
                name: "DeletedByUserId",
                table: "Advisors");

            migrationBuilder.DropColumn(
                name: "DeletionReason",
                table: "Advisors");
        }
    }
}
