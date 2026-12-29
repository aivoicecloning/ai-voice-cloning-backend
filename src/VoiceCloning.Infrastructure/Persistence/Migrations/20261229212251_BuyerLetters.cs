using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VoiceCloning.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BuyerLetters : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Agreement",
                schema: "billing",
                table: "orders",
                type: "character varying(1500)",
                maxLength: 1500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ConfirmedAt",
                schema: "billing",
                table: "orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Email",
                schema: "billing",
                table: "orders",
                type: "character varying(320)",
                maxLength: 320,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "HasPromo",
                schema: "billing",
                table: "orders",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Locale",
                schema: "billing",
                table: "orders",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "WithdrawalConfirmedAt",
                schema: "billing",
                table: "orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WithdrawalEmail",
                schema: "billing",
                table: "orders",
                type: "character varying(320)",
                maxLength: 320,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WithdrawalName",
                schema: "billing",
                table: "orders",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "WithdrawnAt",
                schema: "billing",
                table: "orders",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Agreement",
                schema: "billing",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "ConfirmedAt",
                schema: "billing",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "Email",
                schema: "billing",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "HasPromo",
                schema: "billing",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "Locale",
                schema: "billing",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "WithdrawalConfirmedAt",
                schema: "billing",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "WithdrawalEmail",
                schema: "billing",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "WithdrawalName",
                schema: "billing",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "WithdrawnAt",
                schema: "billing",
                table: "orders");
        }
    }
}
