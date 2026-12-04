using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DeckZa.Infrastructure.Migrations.Main
{
    /// <summary>
    /// TASK3-012 data-only (S1a/S2a, tanpa migrasi skema): normalisasi last_activity
    /// ke UTC + backfill baris null = now, agar enforcement idle tidak memaksa logout
    /// massal saat deploy. Konvensi TASK2-017: Down() no-op.
    /// </summary>
    public partial class BackfillSessionLastActivityUtc : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                UPDATE um_user_app_session
                SET last_activity = GETUTCDATE()
                WHERE last_activity IS NULL OR last_activity <> GETUTCDATE();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // No-op: normalisasi waktu, jangan kembalikan nilai lama (konvensi TASK2-017).
        }
    }
}
