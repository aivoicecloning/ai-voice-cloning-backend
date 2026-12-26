using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VoiceCloning.Domain.Identity;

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
