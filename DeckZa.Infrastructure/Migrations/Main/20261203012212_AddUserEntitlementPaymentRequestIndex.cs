using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DeckZa.Infrastructure.Migrations.Main
{
    /// <inheritdoc />
    public partial class AddUserEntitlementPaymentRequestIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_tb_user_entitlement_payment_request_id",
                table: "tb_user_entitlement",
                column: "payment_request_id",
                unique: true,
                filter: "[payment_request_id] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_tb_user_entitlement_payment_request_id",
                table: "tb_user_entitlement");
        }
    }
}
