using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DeckZa.Infrastructure.Migrations.Main
{
    /// <summary>
    /// TASK3-013 (T2a, satu migration): enum 14-17 + backfill status_approval dari
    /// status + tulis ulang index unik pending + DROP COLUMN status. Urutan sesuai
    /// dokumen §4.4 — backfill sebelum drop. Down() no-op (konvensi TASK2-017).
    /// </summary>
    public partial class DropPaymentStatusColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1) Enum status_approval 14-17 (idempoten — untuk DB production; seeder JSON hanya dev).
            migrationBuilder.Sql(
                """
                INSERT INTO enum_status_approval (status_code, status_name)
                SELECT v.status_code, v.status_name
                FROM (VALUES (14, 'Issued'), (15, 'Perpetual'), (16, 'Active'), (17, 'Expired')) AS v(status_code, status_name)
                WHERE NOT EXISTS (SELECT 1 FROM enum_status_approval e WHERE e.status_code = v.status_code);
                """);

            // 2) Backfill status_approval dari status sebelum kolom dihapus.
            migrationBuilder.Sql(
                """
                UPDATE tb_payment_request
                SET status_approval = CASE status
                        WHEN 'PENDING'  THEN 2
                        WHEN 'APPROVED' THEN 4
                        WHEN 'REJECTED' THEN 5
                        ELSE 2
                    END,
                    approved_by = CASE status WHEN 'APPROVED' THEN reviewed_by ELSE approved_by END,
                    approved_date = CASE status WHEN 'APPROVED' THEN reviewed_date ELSE approved_date END,
                    modified_by = reviewed_by,
                    modified_date = reviewed_date
                WHERE status_approval IS NULL;

                UPDATE tb_payment_invoice
                SET status_approval = 14,
                    approved_by = modified_by,
                    approved_date = modified_date
                WHERE status_approval IS NULL;

                DELETE FROM tb_parameter_system_detail
                WHERE table_name IN ('tb_payment_request', 'tb_payment_invoice')
                  AND field_name = 'status';
                """);

            // 3) Index unik pending: filter lama memakai kolom status yang akan dihapus.
            migrationBuilder.DropIndex(
                name: "UX_tb_payment_request_pending",
                table: "tb_payment_request");

            migrationBuilder.CreateIndex(
                name: "UX_tb_payment_request_pending",
                table: "tb_payment_request",
                column: "user_id",
                unique: true,
                filter: "[status_approval] = 2 AND [is_deleted] = 0");

            // 4) Kolom status (varchar) dihapus — status_approval jadi satu-satunya sumber.
            migrationBuilder.DropColumn(
                name: "status",
                table: "tb_payment_request");

            migrationBuilder.DropColumn(
                name: "status",
                table: "tb_payment_invoice");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // No-op: rollback dibiarkan kosong — data lama tidak direkonstruksi (konvensi TASK2-017).
        }
    }
}
