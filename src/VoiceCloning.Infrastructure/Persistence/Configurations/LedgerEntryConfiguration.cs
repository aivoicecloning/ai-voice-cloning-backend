using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VoiceCloning.Domain.Billing;

namespace VoiceCloning.Infrastructure.Persistence.Configurations;

internal sealed class LedgerEntryConfiguration : IEntityTypeConfiguration<LedgerEntry>
{
    public void Configure(EntityTypeBuilder<LedgerEntry> builder)
    {
        builder.ToTable("ledger", "billing");
        builder.Property(e => e.Type).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(e => new { e.Type, e.ReferenceId }).IsUnique();
        builder.HasIndex(e => e.UserId);
    }
}
