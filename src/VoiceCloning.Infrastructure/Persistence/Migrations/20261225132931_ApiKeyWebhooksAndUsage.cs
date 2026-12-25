using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VoiceCloning.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ApiKeyWebhooksAndUsage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ApiKeyId",
                schema: "voices",
                table: "trainings",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ApiKeyId",
                schema: "speech",
                table: "jobs",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "CanManage",
                schema: "identity",
                table: "api_keys",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "CanReadLibrary",
                schema: "identity",
                table: "api_keys",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastUsedAt",
                schema: "identity",
                table: "api_keys",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "Orders",
                schema: "identity",
                table: "api_keys",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "TokenLimit",
                schema: "identity",
                table: "api_keys",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "TokensRefunded",
                schema: "identity",
                table: "api_keys",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "TokensSpent",
                schema: "identity",
                table: "api_keys",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<string>(
                name: "WebhookUrl",
                schema: "identity",
                table: "api_keys",
                type: "character varying(1024)",
                maxLength: 1024,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "webhook_deliveries",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ApiKeyId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Payload = table.Column<string>(type: "character varying(10000)", maxLength: 10000, nullable: false),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    NextAttemptAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LockedUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    FinishedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_webhook_deliveries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_webhook_deliveries_api_keys_ApiKeyId",
                        column: x => x.ApiKeyId,
                        principalSchema: "identity",
                        principalTable: "api_keys",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_webhook_deliveries_ApiKeyId",
                schema: "identity",
                table: "webhook_deliveries",
                column: "ApiKeyId");

            migrationBuilder.CreateIndex(
                name: "IX_webhook_deliveries_Status_NextAttemptAt",
                schema: "identity",
                table: "webhook_deliveries",
                columns: new[] { "Status", "NextAttemptAt" });

            migrationBuilder.CreateIndex(
                name: "IX_webhook_deliveries_UserId_CreatedAt",
                schema: "identity",
                table: "webhook_deliveries",
                columns: new[] { "UserId", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "webhook_deliveries",
                schema: "identity");

            migrationBuilder.DropColumn(
                name: "ApiKeyId",
                schema: "voices",
                table: "trainings");

            migrationBuilder.DropColumn(
                name: "ApiKeyId",
                schema: "speech",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "CanManage",
                schema: "identity",
                table: "api_keys");

            migrationBuilder.DropColumn(
                name: "CanReadLibrary",
                schema: "identity",
                table: "api_keys");

            migrationBuilder.DropColumn(
                name: "LastUsedAt",
                schema: "identity",
                table: "api_keys");

            migrationBuilder.DropColumn(
                name: "Orders",
                schema: "identity",
                table: "api_keys");

            migrationBuilder.DropColumn(
                name: "TokenLimit",
                schema: "identity",
                table: "api_keys");

            migrationBuilder.DropColumn(
                name: "TokensRefunded",
                schema: "identity",
                table: "api_keys");

            migrationBuilder.DropColumn(
                name: "TokensSpent",
                schema: "identity",
                table: "api_keys");

            migrationBuilder.DropColumn(
                name: "WebhookUrl",
                schema: "identity",
                table: "api_keys");
        }
    }
}
