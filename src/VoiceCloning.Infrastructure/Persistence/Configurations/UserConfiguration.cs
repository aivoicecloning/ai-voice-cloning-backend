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

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users", "identity");
        builder.Property(u => u.GoogleSubject).HasMaxLength(255);
        builder.Property(u => u.Email).HasMaxLength(320);
        builder.Property(u => u.DisplayName).HasMaxLength(200);
        builder.HasIndex(u => u.GoogleSubject).IsUnique();
        builder.HasIndex(u => u.TelegramId).IsUnique();
        builder.HasIndex(u => u.CreatedAt).HasFilter("\"GoogleSubject\" IS NULL AND \"TelegramId\" IS NULL");
    }
}
