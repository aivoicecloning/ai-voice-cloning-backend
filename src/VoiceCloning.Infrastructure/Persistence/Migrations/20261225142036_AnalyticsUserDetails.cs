using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VoiceCloning.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AnalyticsUserDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Country",
                schema: "analytics",
                table: "events",
                type: "character varying(2)",
                maxLength: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Email",
                schema: "analytics",
                table: "events",
                type: "character varying(320)",
                maxLength: 320,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IpAddress",
                schema: "analytics",
                table: "events",
                type: "character varying(45)",
                maxLength: 45,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "UserId",
                schema: "analytics",
                table: "events",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_events_Country",
                schema: "analytics",
                table: "events",
                column: "Country");

            migrationBuilder.CreateIndex(
                name: "IX_events_IpAddress",
                schema: "analytics",
                table: "events",
                column: "IpAddress");

            migrationBuilder.CreateIndex(
                name: "IX_events_UserId",
                schema: "analytics",
                table: "events",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_events_Country",
                schema: "analytics",
                table: "events");

            migrationBuilder.DropIndex(
                name: "IX_events_IpAddress",
                schema: "analytics",
                table: "events");

            migrationBuilder.DropIndex(
                name: "IX_events_UserId",
                schema: "analytics",
                table: "events");

            migrationBuilder.DropColumn(
                name: "Country",
                schema: "analytics",
                table: "events");

            migrationBuilder.DropColumn(
                name: "Email",
                schema: "analytics",
                table: "events");

            migrationBuilder.DropColumn(
                name: "IpAddress",
                schema: "analytics",
                table: "events");

            migrationBuilder.DropColumn(
                name: "UserId",
                schema: "analytics",
                table: "events");
        }
    }
}
