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

internal sealed class VoiceConfiguration : IEntityTypeConfiguration<Voice>
{
    public void Configure(EntityTypeBuilder<Voice> builder)
    {
        builder.ToTable("voices", "voices");
        builder.Property(v => v.Name).HasMaxLength(60);
        builder.Property(v => v.Language).HasMaxLength(10);
        builder.Property(v => v.SampleKey).HasMaxLength(200);
        builder.Property(v => v.Transcript).HasMaxLength(1000);
        builder.Property(v => v.AdapterKey).HasMaxLength(200);
        builder.HasIndex(v => v.OwnerId);
    }
}
