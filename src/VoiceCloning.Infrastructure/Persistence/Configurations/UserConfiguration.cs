using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VoiceCloning.Domain.Identity;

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
