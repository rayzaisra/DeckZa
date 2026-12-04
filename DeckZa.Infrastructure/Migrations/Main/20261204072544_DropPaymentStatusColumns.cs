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
            // 1) Enum status_approval 14-17 (idempoten — untuk DB production).
            migrationBuilder.Sql(
                """
                IF COL_LENGTH('dbo.enum_status_approval', 'status_code') IS NOT NULL
                BEGIN
                    INSERT INTO enum_status_approval (status_code, status_name)
                    SELECT v.status_code, v.status_name
                    FROM (VALUES (14, 'Issued'), (15, 'Perpetual'), (16, 'Active'), (17, 'Expired')) AS v(status_code, status_name)
                    WHERE NOT EXISTS (SELECT 1 FROM enum_status_approval e WHERE e.status_code = v.status_code);
                END
                """);

            // 2) Backfill status_approval dari status — hanya bila kolom status masih ada
            //    (kebal bila kolom sudah ter-drop sebelumnya), lalu purge metadata field
            //    dinamis lama yang masih merujuk kolom status.
            migrationBuilder.Sql(
                """
                IF COL_LENGTH('dbo.tb_payment_request', 'status') IS NOT NULL
                BEGIN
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
                END

                IF COL_LENGTH('dbo.tb_payment_invoice', 'status') IS NOT NULL
                BEGIN
                    UPDATE tb_payment_invoice
                    SET status_approval = 14,
                        approved_by = modified_by,
                        approved_date = modified_date
                    WHERE status_approval IS NULL;
                END

                DELETE FROM tb_parameter_system_detail
                WHERE table_name IN ('tb_payment_request', 'tb_payment_invoice')
                  AND field_name = 'status';
                """);

            // 3) Index unik pending: tulis ulang dengan filter status_approval.
            migrationBuilder.Sql(
                """
                IF EXISTS (SELECT 1 FROM sys.indexes
                           WHERE name = 'UX_tb_payment_request_pending'
                             AND object_id = OBJECT_ID('dbo.tb_payment_request'))
                BEGIN
                    DROP INDEX UX_tb_payment_request_pending ON dbo.tb_payment_request;
                END

                CREATE UNIQUE INDEX UX_tb_payment_request_pending
                ON dbo.tb_payment_request (user_id)
                WHERE [status_approval] = 2 AND [is_deleted] = 0;
                """);

            // 4) Kolom status (varchar) dihapus — kondisional, aman bila sudah tidak ada.
            migrationBuilder.Sql(
                """
                IF COL_LENGTH('dbo.tb_payment_request', 'status') IS NOT NULL
                    ALTER TABLE dbo.tb_payment_request DROP COLUMN [status];

                IF COL_LENGTH('dbo.tb_payment_invoice', 'status') IS NOT NULL
                    ALTER TABLE dbo.tb_payment_invoice DROP COLUMN [status];
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // No-op: rollback dibiarkan kosong — data lama tidak direkonstruksi (konvensi TASK2-017).
        }
    }
}
