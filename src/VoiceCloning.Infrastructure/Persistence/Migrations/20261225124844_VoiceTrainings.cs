using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VoiceCloning.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class VoiceTrainings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AdapterKey",
                schema: "voices",
                table: "voices",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "trainings",
                schema: "voices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    VoiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Language = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ExternalId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ErrorCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_trainings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_trainings_voices_VoiceId",
                        column: x => x.VoiceId,
                        principalSchema: "voices",
                        principalTable: "voices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_trainings_UserId_CreatedAt",
                schema: "voices",
                table: "trainings",
                columns: new[] { "UserId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_trainings_VoiceId_CreatedAt",
                schema: "voices",
                table: "trainings",
                columns: new[] { "VoiceId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_trainings_VoiceId_Unfinished",
                schema: "voices",
                table: "trainings",
                column: "VoiceId",
                unique: true,
                filter: "\"Status\" IN ('Queued', 'Running')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "trainings",
                schema: "voices");

            migrationBuilder.DropColumn(
                name: "AdapterKey",
                schema: "voices",
                table: "voices");
        }
    }
}
