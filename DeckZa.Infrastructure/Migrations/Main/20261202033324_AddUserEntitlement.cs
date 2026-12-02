using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DeckZa.Infrastructure.Migrations.Main
{
    /// <inheritdoc />
    public partial class AddUserEntitlement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tb_user_entitlement",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false),
                    plan_id = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    payment_request_id = table.Column<long>(type: "bigint", nullable: true),
                    source = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    starts_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    expires_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    is_revoked = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    revoked_by = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true),
                    revoked_date = table.Column<DateTime>(type: "datetime2", nullable: true),
                    revoke_reason = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    is_active = table.Column<bool>(type: "bit", nullable: true),
                    is_deleted = table.Column<bool>(type: "bit", nullable: true),
                    created_by = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: true),
                    created_date = table.Column<DateTime>(type: "datetime", nullable: true),
                    modified_by = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: true),
                    modified_date = table.Column<DateTime>(type: "datetime", nullable: true),
                    deleted_by = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: true),
                    deleted_date = table.Column<DateTime>(type: "datetime", nullable: true),
                    status_approval = table.Column<int>(type: "int", nullable: true),
                    is_locked = table.Column<bool>(type: "bit", nullable: true),
                    is_default = table.Column<bool>(type: "bit", nullable: true),
                    approved_by = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: true),
                    approved_date = table.Column<DateTime>(type: "datetime", nullable: true),
                    approval_type_id = table.Column<string>(type: "varchar(2)", maxLength: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tb_user_entitlement", x => x.id);
                    table.ForeignKey(
                        name: "FK_tb_user_entitlement_rf_plan_plan_id",
                        column: x => x.plan_id,
                        principalTable: "rf_plan",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_tb_user_entitlement_expires_at",
                table: "tb_user_entitlement",
                column: "expires_at");

            migrationBuilder.CreateIndex(
                name: "IX_tb_user_entitlement_plan_id",
                table: "tb_user_entitlement",
                column: "plan_id");

            migrationBuilder.CreateIndex(
                name: "IX_tb_user_entitlement_user_id_plan_id_is_deleted",
                table: "tb_user_entitlement",
                columns: new[] { "user_id", "plan_id", "is_deleted" });

            // TASK3-001 — prasyarat plan gratis (wajib sebelum backfill).
            // Fallback gerbang entitlement (TASK3-002) identifikasi plan gratis via
            // price_amount <= 0; bila tidak tepat satu, migrasi dibatalkan.
            // Instalasi baru (rf_plan masih kosong saat migrasi, seeding jalan setelahnya) dilewati.
            migrationBuilder.Sql(
                """
                DECLARE @plan_rows int = (SELECT COUNT(*) FROM rf_plan);
                DECLARE @free_plan_count int =
                    (SELECT COUNT(*) FROM rf_plan
                     WHERE price_amount <= 0 AND is_active = 1 AND is_deleted = 0);

                IF @plan_rows > 0
                   AND (@free_plan_count <> 1
                        OR NOT EXISTS (SELECT 1 FROM rf_plan
                                       WHERE price_amount <= 0 AND is_active = 1 AND is_deleted = 0
                                         AND id = 'PLAN-GUEST' AND order_seq = 1))
                    THROW 50001, 'AddUserEntitlement prerequisite failed: rf_plan must contain exactly one active free plan (price_amount <= 0, PLAN-GUEST, order_seq = 1). Fix rf_plan before running this migration.', 1;
                """);

            // Backfill 1 — MIGRATION: satu entitlement per payment request APPROVED.
            // expires_at = NULL bila plan one-time (permanen). starts_at fallback ke
            // created_date bila activated_from kosong. Idempoten via NOT EXISTS.
            migrationBuilder.Sql(
                """
                INSERT INTO tb_user_entitlement (user_id, plan_id, payment_request_id, source,
                                                 starts_at, expires_at, is_revoked,
                                                 status_approval, is_active, is_deleted,
                                                 is_locked, is_default, created_by, created_date)
                SELECT r.user_id, r.plan_id, r.id, 'MIGRATION',
                       COALESCE(r.activated_from, r.created_date, GETDATE()),
                       IIF(p.billing_period = 'ONE_TIME', NULL, r.activated_to),
                       0,
                       -- status_approval = 15 (Perpetual) bila one-time / tanpa expiry,
                       -- 16 (Active) bila subscription yang masih berlaku (TASK3-013)
                       IIF(p.billing_period = 'ONE_TIME' OR r.activated_to IS NULL, 15,
                           IIF(r.activated_to > GETDATE(), 16, 17)),
                       1, 0, 0, 0, 'system', GETDATE()
                FROM tb_payment_request r
                JOIN rf_plan p ON p.id = r.plan_id
                WHERE r.status_approval = 4
                  AND r.is_deleted = 0
                  AND NOT EXISTS (
                      SELECT 1 FROM tb_user_entitlement e
                      WHERE e.payment_request_id = r.id AND e.is_deleted = 0);
                """);

            // Backfill 2 — ADMIN_GRANT: user ber-grup berbayar TANPA payment request
            // approved (dibuat admin / hasil seed sebelum fitur billing) tetap
            // mendapat entitlement agar tidak turun ke plan gratis saat ONE_TIME.
            migrationBuilder.Sql(
                """
                INSERT INTO tb_user_entitlement (user_id, plan_id, payment_request_id, source,
                                                 starts_at, expires_at, is_revoked,
                                                 status_approval, is_active, is_deleted,
                                                 is_locked, is_default, created_by, created_date)
                SELECT DISTINCT ug.user_id, p.id, NULL, 'ADMIN_GRANT',
                       COALESCE(u.created_date, GETDATE()), NULL, 0,
                       15, 1, 0, 0, 0, 'system', GETDATE()
                FROM um_user_group ug
                JOIN rf_plan p ON p.upgrade_group_id = ug.group_id
                JOIN um_user_app u ON u.user_id = ug.user_id
                WHERE ug.is_active = 1 AND ug.is_deleted = 0 AND ug.group_id <> '99'
                  AND p.price_amount > 0 AND p.is_active = 1 AND p.is_deleted = 0
                  AND NOT EXISTS (
                      SELECT 1 FROM tb_user_entitlement e
                      WHERE e.user_id = ug.user_id AND e.plan_id = p.id AND e.is_deleted = 0);
                """);

            // Isi pointer plan aktif HANYA bila masih NULL/kosong; bila user punya
            // beberapa entitlement, ambil yang starts_at terbaru.
            migrationBuilder.Sql(
                """
                UPDATE u
                SET u.plan_id = e.plan_id
                FROM um_user_app u
                CROSS APPLY (
                    SELECT TOP (1) e2.plan_id
                    FROM tb_user_entitlement e2
                    WHERE e2.user_id = u.user_id AND e2.is_deleted = 0 AND e2.plan_id <> 'PLAN-GUEST'
                    ORDER BY e2.starts_at DESC, e2.id DESC
                ) e
                WHERE (u.plan_id IS NULL OR u.plan_id = '');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // No-op (konvensi TASK2-017): jangan pernah menghapus data nyata saat rollback.
        }
    }
}
