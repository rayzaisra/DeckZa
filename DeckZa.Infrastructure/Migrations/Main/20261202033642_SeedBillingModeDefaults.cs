using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DeckZa.Infrastructure.Migrations.Main
{
    /// <summary>
    /// Data-only: menambah key rf_default_value untuk mode bisnis (TASK3-001).
    /// BILL_MODE = ONE_TIME | SUBSCRIPTION (kebijakan aktif gerbang entitlement),
    /// BILL_RMDAY = reminder hari sebelum subscription habis.
    /// Idempoten: INSERT ... IF NOT EXISTS per def_code (bukan MERGE) agar tidak
    /// menimpa nilai yang sudah diubah admin via Parameter Maker.
    /// </summary>
    public partial class SeedBillingModeDefaults : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                IF NOT EXISTS (SELECT 1 FROM rf_default_value WHERE def_code = 'BILL_MODE')
                    INSERT INTO rf_default_value (def_code, def_name, def_value, is_active, is_deleted, status_approval, is_locked, created_by, created_date)
                    VALUES ('BILL_MODE', 'Billing mode (ONE_TIME/SUBSCRIPTION)', 'ONE_TIME', 1, 0, 4, 0, 'system', SYSUTCDATETIME());

                IF NOT EXISTS (SELECT 1 FROM rf_default_value WHERE def_code = 'BILL_RMDAY')
                    INSERT INTO rf_default_value (def_code, def_name, def_value, is_active, is_deleted, status_approval, is_locked, created_by, created_date)
                    VALUES ('BILL_RMDAY', 'Renewal reminder days', '7', 1, 0, 4, 0, 'system', SYSUTCDATETIME());
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // No-op: data referensi, jangan hapus saat rollback (konvensi TASK2-017).
        }
    }
}
