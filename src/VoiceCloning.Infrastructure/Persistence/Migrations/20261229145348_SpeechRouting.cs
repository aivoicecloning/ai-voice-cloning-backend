using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VoiceCloning.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SpeechRouting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ExternalAllowedAt",
                schema: "identity",
                table: "users",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "job_heartbeats",
                schema: "speech",
                columns: table => new
                {
                    JobId = table.Column<Guid>(type: "uuid", nullable: false),
                    SeenAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_job_heartbeats", x => x.JobId);
                    table.ForeignKey(
                        name: "FK_job_heartbeats_jobs_JobId",
                        column: x => x.JobId,
                        principalSchema: "speech",
                        principalTable: "jobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "job_heartbeats",
                schema: "speech");

            migrationBuilder.DropColumn(
                name: "ExternalAllowedAt",
                schema: "identity",
                table: "users");
        }
    }
}
