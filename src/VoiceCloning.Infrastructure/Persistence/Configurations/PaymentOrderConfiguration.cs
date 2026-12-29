using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Infrastructure.Persistence.Configurations;

internal sealed class PaymentOrderConfiguration : IEntityTypeConfiguration<PaymentOrder>
{
    public void Configure(EntityTypeBuilder<PaymentOrder> builder)
    {
        builder.ToTable("orders", "billing");
        builder.Property(o => o.PackageId).HasMaxLength(50);
        builder.Property(o => o.Price).HasPrecision(12, 2);
        builder.Property(o => o.Currency).HasMaxLength(3);
        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(o => o.TermsVersion).HasMaxLength(20);
        builder.Property(o => o.Agreement).HasMaxLength(1500);
        builder.Property(o => o.Email).HasMaxLength(320);
        builder.Property(o => o.Locale).HasMaxLength(20);
        builder.Property(o => o.WithdrawalName).HasMaxLength(200);
        builder.Property(o => o.WithdrawalEmail).HasMaxLength(320);
        builder.Property(o => o.CheckoutId).HasMaxLength(100);
        builder.HasIndex(o => o.UserId);
    }
}
