using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudentAdvisory.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AuditTrail : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Category",
                table: "AuditLogs",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "DataChange");

            migrationBuilder.AddColumn<Guid>(
                name: "SubjectStudentId",
                table: "AuditLogs",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TraceId",
                table: "AuditLogs",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_Category_Action_Timestamp",
                table: "AuditLogs",
                columns: new[] { "Category", "Action", "Timestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_SubjectStudentId",
                table: "AuditLogs",
                column: "SubjectStudentId");

            // Log kayıtları değiştirilemez ve silinemez: uygulamada bir hata olsa veya biri veritabanına doğrudan
            // bağlansa bile UPDATE, DELETE ve TRUNCATE reddedilir. (Elle eklendi; EF Core tetikleyici üretmez.)
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION audit_logs_immutable() RETURNS trigger AS $$
                BEGIN
                    RAISE EXCEPTION 'AuditLogs kayıtları değiştirilemez veya silinemez (işlem: %)', TG_OP
                        USING ERRCODE = 'insufficient_privilege';
                END;
                $$ LANGUAGE plpgsql;

                CREATE TRIGGER trg_audit_logs_immutable
                    BEFORE UPDATE OR DELETE ON "AuditLogs"
                    FOR EACH ROW EXECUTE FUNCTION audit_logs_immutable();

                CREATE TRIGGER trg_audit_logs_no_truncate
                    BEFORE TRUNCATE ON "AuditLogs"
                    FOR EACH STATEMENT EXECUTE FUNCTION audit_logs_immutable();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS trg_audit_logs_no_truncate ON "AuditLogs";
                DROP TRIGGER IF EXISTS trg_audit_logs_immutable ON "AuditLogs";
                DROP FUNCTION IF EXISTS audit_logs_immutable();
                """);

            migrationBuilder.DropIndex(
                name: "IX_AuditLogs_Category_Action_Timestamp",
                table: "AuditLogs");

            migrationBuilder.DropIndex(
                name: "IX_AuditLogs_SubjectStudentId",
                table: "AuditLogs");

            migrationBuilder.DropColumn(
                name: "Category",
                table: "AuditLogs");

            migrationBuilder.DropColumn(
                name: "SubjectStudentId",
                table: "AuditLogs");

            migrationBuilder.DropColumn(
                name: "TraceId",
                table: "AuditLogs");
        }
    }
}
