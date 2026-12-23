using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VoiceCloning.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TelegramSignIn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_users_CreatedAt",
                schema: "identity",
                table: "users");

            migrationBuilder.AddColumn<long>(
                name: "TelegramId",
                schema: "identity",
                table: "users",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_users_CreatedAt",
                schema: "identity",
                table: "users",
                column: "CreatedAt",
                filter: "\"GoogleSubject\" IS NULL AND \"TelegramId\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_users_TelegramId",
                schema: "identity",
                table: "users",
                column: "TelegramId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_users_CreatedAt",
                schema: "identity",
                table: "users");

            migrationBuilder.DropIndex(
                name: "IX_users_TelegramId",
                schema: "identity",
                table: "users");

            migrationBuilder.DropColumn(
                name: "TelegramId",
                schema: "identity",
                table: "users");

            migrationBuilder.CreateIndex(
                name: "IX_users_CreatedAt",
                schema: "identity",
                table: "users",
                column: "CreatedAt",
                filter: "\"GoogleSubject\" IS NULL");
        }
    }
}
