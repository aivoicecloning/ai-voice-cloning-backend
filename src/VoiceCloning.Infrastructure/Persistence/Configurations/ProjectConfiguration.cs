using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Infrastructure.Persistence.Configurations;

internal sealed class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
    public void Configure(EntityTypeBuilder<Project> builder)
    {
        builder.ToTable("projects", "speech");
        builder.Property(p => p.Name).HasMaxLength(60);
        builder.HasIndex(p => p.UserId, "IX_projects_UserId_Default").IsUnique().HasFilter("\"IsDefault\"");
        builder.HasIndex(p => new { p.UserId, p.CreatedAt });
    }
}
