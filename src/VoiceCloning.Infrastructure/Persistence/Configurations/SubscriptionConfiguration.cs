using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Infrastructure.Persistence.Configurations;

internal sealed class SubscriptionConfiguration : IEntityTypeConfiguration<Subscription>
{
    public void Configure(EntityTypeBuilder<Subscription> builder)
    {
        builder.ToTable("subscriptions", "billing");
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.PackageId).HasMaxLength(50);
        builder.HasIndex(s => s.UserId);
    }
}
