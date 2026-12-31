using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VoiceCloning.Domain.Analytics;

namespace VoiceCloning.Infrastructure.Persistence.Configurations;

internal sealed class AnalyticsEventConfiguration : IEntityTypeConfiguration<AnalyticsEvent>
{
    public void Configure(EntityTypeBuilder<AnalyticsEvent> builder)
    {
        builder.ToTable("events", "analytics");
        builder.Property(e => e.Name).HasMaxLength(40);
        builder.Property(e => e.Path).HasMaxLength(200);
        builder.Property(e => e.Locale).HasMaxLength(10);
        builder.Property(e => e.ReferrerHost).HasMaxLength(200);
        builder.Property(e => e.Email).HasMaxLength(320);
        builder.Property(e => e.IpAddress).HasMaxLength(45);
        builder.Property(e => e.Country).HasMaxLength(2);
        builder.Property(e => e.Source).HasMaxLength(20);
        builder.HasIndex(e => e.CreatedAt);
        builder.HasIndex(e => e.UserId);
        builder.HasIndex(e => e.IpAddress);
        builder.HasIndex(e => e.Country);
    }
}
