using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Infrastructure.Persistence.Configurations;

internal sealed class ProjectTextConfiguration : IEntityTypeConfiguration<ProjectText>
{
    public void Configure(EntityTypeBuilder<ProjectText> builder)
    {
        builder.ToTable("project_texts", "speech");
        builder.Property(t => t.Name).HasMaxLength(60);
        // Without it a text merged in one tab and voiced in another would be lost or voiced with old words.
        builder.Property<uint>("Version").IsRowVersion();
        builder.HasIndex(t => new { t.ProjectId, t.CreatedAt });
        builder.HasOne<Project>().WithMany().HasForeignKey(t => t.ProjectId).OnDelete(DeleteBehavior.Cascade);
    }
}
