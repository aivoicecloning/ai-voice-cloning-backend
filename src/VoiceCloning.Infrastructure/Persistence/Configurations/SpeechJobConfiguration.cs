using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VoiceCloning.Domain.Analytics;
using VoiceCloning.Domain.Billing;
using VoiceCloning.Domain.Identity;
using VoiceCloning.Domain.Speech;
using VoiceCloning.Domain.Support;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Infrastructure.Persistence.Configurations;

internal sealed class SpeechJobConfiguration : IEntityTypeConfiguration<SpeechJob>
{
    public void Configure(EntityTypeBuilder<SpeechJob> builder)
    {
        builder.ToTable("jobs", "speech");
        builder.Property(j => j.Name).HasMaxLength(100);
        builder.Property(j => j.VoiceName).HasMaxLength(60);
        builder.Property(j => j.Language).HasMaxLength(10);
        builder.Property(j => j.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(j => j.AudioKey).HasMaxLength(200);
        builder.Property(j => j.AudioContentType).HasMaxLength(50);
        builder.Property(j => j.ErrorCode).HasMaxLength(50);
        builder.Property<uint>("Version").IsRowVersion();
        // Nobody reads it any more. The version before this one cannot be started again without the column.
        builder.Property<bool>("Translate");
        // The version before this one does not know the column.
        builder.Property(j => j.Number).HasDefaultValue(1).HasSentinel(0);
        builder.HasIndex(j => new { j.UserId, j.CreatedAt });
        builder.HasIndex(j => new { j.ProjectId, j.CreatedAt });
        // Recordings have files, so they are deleted one by one before their project.
        builder.HasOne<Project>().WithMany().HasForeignKey(j => j.ProjectId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(j => j.Source).WithMany().HasForeignKey(j => j.TextId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(j => new { j.Status, j.UpdatedAt });
    }
}
