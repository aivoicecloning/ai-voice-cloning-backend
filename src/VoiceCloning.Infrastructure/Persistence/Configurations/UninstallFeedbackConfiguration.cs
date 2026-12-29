using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VoiceCloning.Domain.Support;

namespace VoiceCloning.Infrastructure.Persistence.Configurations;

internal sealed class UninstallFeedbackConfiguration : IEntityTypeConfiguration<UninstallFeedback>
{
    public void Configure(EntityTypeBuilder<UninstallFeedback> builder)
    {
        builder.ToTable("uninstall_feedback", "support");
        builder.Property(f => f.Text).HasMaxLength(2000);
        builder.Property(f => f.Locale).HasMaxLength(10);
        builder.HasIndex(f => f.CreatedAt);
    }
}
