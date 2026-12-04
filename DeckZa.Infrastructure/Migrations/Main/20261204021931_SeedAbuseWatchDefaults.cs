using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DeckZa.Infrastructure.Migrations.Main
{
    /// <inheritdoc />
    public partial class SeedAbuseWatchDefaults : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                IF NOT EXISTS (SELECT 1 FROM rf_default_value WHERE def_code = 'ABUSE_RGIP')
                    INSERT INTO rf_default_value (def_code, def_name, def_value, is_active, is_deleted, status_approval, is_locked, created_by, created_date)
                    VALUES ('ABUSE_RGIP', N'Abuse: max registrations per IP per 24h', N'3', 1, 0, 4, 0, N'system', GETDATE());

                IF NOT EXISTS (SELECT 1 FROM rf_default_value WHERE def_code = 'ABUSE_QTDT')
                    INSERT INTO rf_default_value (def_code, def_name, def_value, is_active, is_deleted, status_approval, is_locked, created_by, created_date)
                    VALUES ('ABUSE_QTDT', N'Abuse: max quota violations per user per day', N'10', 1, 0, 4, 0, N'system', GETDATE());

                IF NOT EXISTS (SELECT 1 FROM rf_default_value WHERE def_code = 'ABUSE_RETAIN_D')
                    INSERT INTO rf_default_value (def_code, def_name, def_value, is_active, is_deleted, status_approval, is_locked, created_by, created_date)
                    VALUES ('ABUSE_RETAIN_D', N'Abuse: log activity retention days', N'90', 1, 0, 4, 0, N'system', GETDATE());
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // No-op: data referensi, jangan hapus saat rollback (konvensi TASK2-017).
        }
    }
}
