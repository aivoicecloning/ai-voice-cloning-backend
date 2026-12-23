using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VoiceCloning.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Payments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CheckoutId",
                schema: "billing",
                table: "orders",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RefundedTokens",
                schema: "billing",
                table: "orders",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CheckoutId",
                schema: "billing",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "RefundedTokens",
                schema: "billing",
                table: "orders");
        }
    }
}
