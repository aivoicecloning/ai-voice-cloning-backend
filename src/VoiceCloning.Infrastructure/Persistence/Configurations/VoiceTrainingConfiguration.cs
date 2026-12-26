using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Infrastructure.Persistence.Configurations;

internal sealed class VoiceTrainingConfiguration : IEntityTypeConfiguration<VoiceTraining>
{
    public void Configure(EntityTypeBuilder<VoiceTraining> builder)
    {
        builder.ToTable("trainings", "voices");
        builder.Property(t => t.Language).HasMaxLength(10);
        builder.Property(t => t.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.ExternalId).HasMaxLength(100);
        builder.Property(t => t.ErrorCode).HasMaxLength(50);
        builder.Property<uint>("Version").IsRowVersion();
        // Trainings have files, so they are deleted one by one before their voice.
        builder.HasOne<Voice>().WithMany().HasForeignKey(t => t.VoiceId).OnDelete(DeleteBehavior.Restrict);
        // Two requests at the same moment must not train one voice twice.
        builder.HasIndex(t => t.VoiceId, "IX_trainings_VoiceId_Unfinished").IsUnique()
            .HasFilter("\"Status\" IN ('Queued', 'Running')");
        builder.HasIndex(t => new { t.VoiceId, t.CreatedAt });
        builder.HasIndex(t => new { t.UserId, t.CreatedAt });
    }
}
