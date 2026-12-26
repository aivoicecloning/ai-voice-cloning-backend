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

internal sealed class SupportMessageConfiguration : IEntityTypeConfiguration<SupportMessage>
{
    public void Configure(EntityTypeBuilder<SupportMessage> builder)
    {
        builder.ToTable("messages", "support");
        builder.Property(m => m.Email).HasMaxLength(320);
        builder.Property(m => m.Subject).HasMaxLength(150);
        builder.Property(m => m.Text).HasMaxLength(5000);
        builder.HasIndex(m => m.UserId);
        builder.HasIndex(m => m.CreatedAt);
    }
}
