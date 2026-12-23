using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VoiceCloning.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TextRecordings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "VoicedAt",
                schema: "speech",
                table: "project_texts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TextId",
                schema: "speech",
                table: "jobs",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            // Recordings made before get a text of their own. Those with the same words in one project share it.
            migrationBuilder.Sql(
                """
                INSERT INTO speech.project_texts ("Id", "ProjectId", "Text", "CreatedAt", "VoicedAt")
                SELECT gen_random_uuid(), "ProjectId", "Text", min("CreatedAt"), min("CreatedAt")
                FROM speech.jobs GROUP BY "ProjectId", "Text";
                UPDATE speech.jobs SET "TextId" = t."Id" FROM speech.project_texts t
                WHERE t."ProjectId" = jobs."ProjectId" AND t."Text" = jobs."Text" AND t."VoicedAt" IS NOT NULL;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_jobs_TextId",
                schema: "speech",
                table: "jobs",
                column: "TextId");

            migrationBuilder.AddForeignKey(
                name: "FK_jobs_project_texts_TextId",
                schema: "speech",
                table: "jobs",
                column: "TextId",
                principalSchema: "speech",
                principalTable: "project_texts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_jobs_project_texts_TextId",
                schema: "speech",
                table: "jobs");

            migrationBuilder.DropIndex(
                name: "IX_jobs_TextId",
                schema: "speech",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "VoicedAt",
                schema: "speech",
                table: "project_texts");

            migrationBuilder.DropColumn(
                name: "TextId",
                schema: "speech",
                table: "jobs");
        }
    }
}
