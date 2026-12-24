using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VoiceCloning.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RecordingNumbers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Number",
                schema: "speech",
                table: "jobs",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.Sql(
                """
                UPDATE speech.jobs SET "Number" = numbered.number
                FROM (SELECT "Id", row_number() OVER (PARTITION BY "TextId", "Language" ORDER BY "CreatedAt", "Id") AS number
                    FROM speech.jobs) AS numbered
                WHERE jobs."Id" = numbered."Id"
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Number",
                schema: "speech",
                table: "jobs");
        }
    }
}
