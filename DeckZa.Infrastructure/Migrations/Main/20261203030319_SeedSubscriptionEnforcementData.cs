using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DeckZa.Infrastructure.Migrations.Main
{
    /// <summary>
    /// Data-only (TASK3-005): seed 2 tipe notifikasi + 2 template email untuk
    /// penegakan expiry & pengingat perpanjangan. Seeder hanya jalan saat
    /// Seed:Enabled, sehingga DB existing/production butuh migrasi ini.
    /// Idempoten: INSERT ... IF NOT EXISTS; konten identik dengan seeder.
    /// </summary>
    public partial class SeedSubscriptionEnforcementData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                IF NOT EXISTS (SELECT 1 FROM rf_notification_type WHERE id = '66666666-6666-6666-6666-666666666666')
                    INSERT INTO rf_notification_type (id, short_text, long_text, href, is_send_mail, is_send_web, status_approval, approval_type_id, is_locked, is_default, is_active, is_deleted, approved_by, approved_date, created_by, created_date)
                    VALUES ('66666666-6666-6666-6666-666666666666', N'Subscription expired', N'Your subscription has expired.', NULL, 0, 1, 4, 'A', 0, 0, 1, 0, N'system', GETDATE(), N'system', GETDATE());

                IF NOT EXISTS (SELECT 1 FROM rf_notification_type WHERE id = '77777777-7777-7777-7777-777777777777')
                    INSERT INTO rf_notification_type (id, short_text, long_text, href, is_send_mail, is_send_web, status_approval, approval_type_id, is_locked, is_default, is_active, is_deleted, approved_by, approved_date, created_by, created_date)
                    VALUES ('77777777-7777-7777-7777-777777777777', N'Subscription expiring soon', N'Your subscription expires soon. Renew it to keep your plan features.', NULL, 0, 1, 4, 'A', 0, 0, 1, 0, N'system', GETDATE(), N'system', GETDATE());

                IF NOT EXISTS (SELECT 1 FROM rf_email_template WHERE template_key = 'SUBSCRIPTION_EXPIRED')
                    INSERT INTO rf_email_template (template_key, subject, body_html, body_text, is_active, is_deleted, created_by, created_date)
                    VALUES ('SUBSCRIPTION_EXPIRED', N'Your DeckZa subscription has expired',
                        N'<p>Hello {{full_name}},</p><p>Your {{plan_name}} subscription expired on {{expires_at}}. Your account has been moved to the free plan.</p><p><a href="{{link}}">Open DeckZa Billing</a></p>',
                        N'Hello {{full_name}},\n\nYour {{plan_name}} subscription expired on {{expires_at}}. Your account has been moved to the free plan.\n\nOpen DeckZa Billing: {{link}}',
                        1, 0, N'system', GETDATE());

                IF NOT EXISTS (SELECT 1 FROM rf_email_template WHERE template_key = 'SUBSCRIPTION_REMINDER')
                    INSERT INTO rf_email_template (template_key, subject, body_html, body_text, is_active, is_deleted, created_by, created_date)
                    VALUES ('SUBSCRIPTION_REMINDER', N'Your DeckZa subscription expires soon',
                        N'<p>Hello {{full_name}},</p><p>Your {{plan_name}} subscription expires on {{expires_at}} ({{days_left}} day(s) left).</p><p>Renew it to keep your plan features.</p><p><a href="{{link}}">Open DeckZa Billing</a></p>',
                        N'Hello {{full_name}},\n\nYour {{plan_name}} subscription expires on {{expires_at}} ({{days_left}} day(s) left).\n\nRenew it to keep your plan features.\n\nOpen DeckZa Billing: {{link}}',
                        1, 0, N'system', GETDATE());
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // No-op: data referensi, jangan hapus saat rollback (konvensi TASK2-017).
        }
    }
}
