using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DeckZa.Infrastructure.Migrations.Main
{
    /// <summary>
    /// Data-only (TASK3-006): menu MNT-PAY-AUD "Subscription Audit" (level D di bawah
    /// MNT-PAY, admin-only) + mapping grup 00. Seeder hanya jalan saat Seed:Enabled,
    /// sehingga DB existing/production butuh migrasi ini (pola TASK2-016).
    /// </summary>
    public partial class SeedSubscriptionAuditMenu : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DECLARE @menuId bigint;

                IF NOT EXISTS (SELECT 1 FROM um_menu WHERE menu_unique = 'MNT-PAY-AUD')
                BEGIN
                    INSERT INTO um_menu (menu_unique, menu_name, menu_url, parent_level_id, menu_unique_parent, menu_icon, order_seq, component_type, status_approval, is_active, is_deleted, is_locked, is_default, created_by, created_date)
                    VALUES ('MNT-PAY-AUD', N'Subscription Audit', '/dashboard/maintenance/subscription-audit', 'D', 'MNT-PAY', 'History', 3, 'DeckZa.Shared.Pages.Maintenance.SubscriptionAudit, DeckZa.Shared', 4, 1, 0, 0, 0, N'system', GETDATE());

                    SET @menuId = SCOPE_IDENTITY();

                    IF NOT EXISTS (SELECT 1 FROM um_group_menu WHERE group_id = '00' AND menu_id = @menuId)
                    BEGIN
                        INSERT INTO um_group_menu (group_id, menu_id, status_approval, is_active, is_deleted, is_locked, is_default, created_by, created_date)
                        VALUES ('00', @menuId, 4, 1, 0, 0, 0, N'system', GETDATE());
                    END
                END
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // No-op: data referensi/menu, jangan hapus saat rollback (konvensi TASK2-017).
        }
    }
}
