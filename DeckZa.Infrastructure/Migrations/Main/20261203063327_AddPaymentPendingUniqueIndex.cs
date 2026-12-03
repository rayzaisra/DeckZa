using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DeckZa.Infrastructure.Migrations.Main
{
    /// <summary>
    /// TASK3-008 §5: idempotensi submit pembayaran — satu user maksimal satu
    /// pengajuan PENDING (mencegah race submit bersamaan). Pra-cek duplikat di
    /// dev DB (2026-12-03): bersih, tidak ada duplikat.
    /// </summary>
    public partial class AddPaymentPendingUniqueIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "UX_tb_payment_request_pending",
                table: "tb_payment_request",
                column: "user_id",
                unique: true,
                filter: "[status] = 'PENDING' AND [is_deleted] = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_tb_payment_request_pending",
                table: "tb_payment_request");
        }
    }
}
