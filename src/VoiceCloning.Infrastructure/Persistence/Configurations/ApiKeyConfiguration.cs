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

internal sealed class ApiKeyConfiguration : IEntityTypeConfiguration<ApiKey>
{
    public void Configure(EntityTypeBuilder<ApiKey> builder)
    {
        builder.ToTable("api_keys", "identity");
        builder.HasOne<User>().WithMany().HasForeignKey(k => k.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.Property(k => k.Name).HasMaxLength(60);
        builder.Property(k => k.Prefix).HasMaxLength(12);
        builder.Property(k => k.Digest).HasMaxLength(64);
        builder.Property(k => k.WebhookUrl).HasMaxLength(1024);
        builder.HasIndex(k => k.Digest).IsUnique();
    }
}
