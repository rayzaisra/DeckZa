using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DeckZa.Infrastructure.Migrations.Audit
{
    /// <inheritdoc />
    public partial class AddAbuseWatchLogIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_tb_log_activity_correlation_id",
                table: "tb_log_activity");

            migrationBuilder.DropIndex(
                name: "IX_tb_log_activity_created_date",
                table: "tb_log_activity");

            migrationBuilder.DropIndex(
                name: "IX_tb_log_activity_status_code_created_date",
                table: "tb_log_activity");

            migrationBuilder.DropIndex(
                name: "IX_tb_log_activity_user_id_created_date",
                table: "tb_log_activity");

            migrationBuilder.CreateIndex(
                name: "IX_tb_log_activity_ip_address_created_date",
                table: "tb_log_activity",
                columns: new[] { "ip_address", "created_date" });

            migrationBuilder.CreateIndex(
                name: "IX_tb_log_activity_path_created_date",
                table: "tb_log_activity",
                columns: new[] { "path", "created_date" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_tb_log_activity_ip_address_created_date",
                table: "tb_log_activity");

            migrationBuilder.DropIndex(
                name: "IX_tb_log_activity_path_created_date",
                table: "tb_log_activity");

            migrationBuilder.CreateIndex(
                name: "IX_tb_log_activity_correlation_id",
                table: "tb_log_activity",
                column: "correlation_id");

            migrationBuilder.CreateIndex(
                name: "IX_tb_log_activity_created_date",
                table: "tb_log_activity",
                column: "created_date");

            migrationBuilder.CreateIndex(
                name: "IX_tb_log_activity_status_code_created_date",
                table: "tb_log_activity",
                columns: new[] { "status_code", "created_date" });

            migrationBuilder.CreateIndex(
                name: "IX_tb_log_activity_user_id_created_date",
                table: "tb_log_activity",
                columns: new[] { "user_id", "created_date" });
        }
    }
}
