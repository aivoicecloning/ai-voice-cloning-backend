using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VoiceCloning.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Projects : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ProjectId",
                schema: "speech",
                table: "jobs",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateTable(
                name: "projects",
                schema: "speech",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    IsDefault = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_projects", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "project_texts",
                schema: "speech",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                    Text = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_project_texts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_project_texts_projects_ProjectId",
                        column: x => x.ProjectId,
                        principalSchema: "speech",
                        principalTable: "projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_jobs_ProjectId_CreatedAt",
                schema: "speech",
                table: "jobs",
                columns: new[] { "ProjectId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_project_texts_ProjectId_CreatedAt",
                schema: "speech",
                table: "project_texts",
                columns: new[] { "ProjectId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_projects_UserId_CreatedAt",
                schema: "speech",
                table: "projects",
                columns: new[] { "UserId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_projects_UserId_Default",
                schema: "speech",
                table: "projects",
                column: "UserId",
                unique: true,
                filter: "\"IsDefault\"");

            // Recordings made before projects existed move to the default project of their owner.
            migrationBuilder.Sql(
                """
                INSERT INTO speech.projects ("Id", "UserId", "Name", "IsDefault", "CreatedAt")
                SELECT gen_random_uuid(), "UserId", 'Default', TRUE, now() FROM speech.jobs GROUP BY "UserId";
                UPDATE speech.jobs SET "ProjectId" = p."Id" FROM speech.projects p WHERE p."UserId" = jobs."UserId";
                """);

            migrationBuilder.AddForeignKey(
                name: "FK_jobs_projects_ProjectId",
                schema: "speech",
                table: "jobs",
                column: "ProjectId",
                principalSchema: "speech",
                principalTable: "projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_jobs_projects_ProjectId",
                schema: "speech",
                table: "jobs");

            migrationBuilder.DropTable(
                name: "project_texts",
                schema: "speech");

            migrationBuilder.DropTable(
                name: "projects",
                schema: "speech");

            migrationBuilder.DropIndex(
                name: "IX_jobs_ProjectId_CreatedAt",
                schema: "speech",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "ProjectId",
                schema: "speech",
                table: "jobs");
        }
    }
}
