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

internal sealed class WebhookDeliveryConfiguration : IEntityTypeConfiguration<WebhookDelivery>
{
    public void Configure(EntityTypeBuilder<WebhookDelivery> builder)
    {
        builder.ToTable("webhook_deliveries", "identity");
        builder.Property(d => d.EventType).HasMaxLength(50);
        builder.Property(d => d.Payload).HasMaxLength(10_000);
        builder.Property(d => d.Status).HasConversion<string>().HasMaxLength(20);
        // A revoked key must not make its events reach the receiver afterwards.
        builder.HasOne<ApiKey>().WithMany().HasForeignKey(d => d.ApiKeyId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(d => new { d.Status, d.NextAttemptAt });
        builder.HasIndex(d => new { d.UserId, d.CreatedAt });
    }
}

internal sealed class DataProtectionKeyConfiguration : IEntityTypeConfiguration<DataProtectionKey>
{
    public void Configure(EntityTypeBuilder<DataProtectionKey> builder) => builder.ToTable("session_keys", "identity");
}

internal sealed class VoiceConfiguration : IEntityTypeConfiguration<Voice>
{
    public void Configure(EntityTypeBuilder<Voice> builder)
    {
        builder.ToTable("voices", "voices");
        builder.Property(v => v.Name).HasMaxLength(60);
        builder.Property(v => v.Language).HasMaxLength(10);
        builder.Property(v => v.SampleKey).HasMaxLength(200);
        builder.Property(v => v.Transcript).HasMaxLength(1000);
        builder.Property(v => v.AdapterKey).HasMaxLength(200);
        builder.HasIndex(v => v.OwnerId);
    }
}

internal sealed class VoiceTrainingConfiguration : IEntityTypeConfiguration<VoiceTraining>
{
    public void Configure(EntityTypeBuilder<VoiceTraining> builder)
    {
        builder.ToTable("trainings", "voices");
        builder.Property(t => t.Language).HasMaxLength(10);
        builder.Property(t => t.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.ExternalId).HasMaxLength(100);
        builder.Property(t => t.ErrorCode).HasMaxLength(50);
        builder.Property<uint>("Version").IsRowVersion();
        // Trainings have files, so they are deleted one by one before their voice.
        builder.HasOne<Voice>().WithMany().HasForeignKey(t => t.VoiceId).OnDelete(DeleteBehavior.Restrict);
        // Two requests at the same moment must not train one voice twice.
        builder.HasIndex(t => t.VoiceId, "IX_trainings_VoiceId_Unfinished").IsUnique()
            .HasFilter("\"Status\" IN ('Queued', 'Running')");
        builder.HasIndex(t => new { t.VoiceId, t.CreatedAt });
        builder.HasIndex(t => new { t.UserId, t.CreatedAt });
    }
}

internal sealed class SpeechJobConfiguration : IEntityTypeConfiguration<SpeechJob>
{
    public void Configure(EntityTypeBuilder<SpeechJob> builder)
    {
        builder.ToTable("jobs", "speech");
        builder.Property(j => j.Name).HasMaxLength(100);
        builder.Property(j => j.VoiceName).HasMaxLength(60);
        builder.Property(j => j.Language).HasMaxLength(10);
        builder.Property(j => j.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(j => j.AudioKey).HasMaxLength(200);
        builder.Property(j => j.AudioContentType).HasMaxLength(50);
        builder.Property(j => j.ErrorCode).HasMaxLength(50);
        builder.Property<uint>("Version").IsRowVersion();
        // Nobody reads it any more. The version before this one cannot be started again without the column.
        builder.Property<bool>("Translate");
        // The version before this one does not know the column.
        builder.Property(j => j.Number).HasDefaultValue(1).HasSentinel(0);
        builder.HasIndex(j => new { j.UserId, j.CreatedAt });
        builder.HasIndex(j => new { j.ProjectId, j.CreatedAt });
        // Recordings have files, so they are deleted one by one before their project.
        builder.HasOne<Project>().WithMany().HasForeignKey(j => j.ProjectId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(j => j.Source).WithMany().HasForeignKey(j => j.TextId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(j => new { j.Status, j.UpdatedAt });
    }
}

internal sealed class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
    public void Configure(EntityTypeBuilder<Project> builder)
    {
        builder.ToTable("projects", "speech");
        builder.Property(p => p.Name).HasMaxLength(60);
        builder.HasIndex(p => p.UserId, "IX_projects_UserId_Default").IsUnique().HasFilter("\"IsDefault\"");
        builder.HasIndex(p => new { p.UserId, p.CreatedAt });
    }
}

internal sealed class ProjectTextConfiguration : IEntityTypeConfiguration<ProjectText>
{
    public void Configure(EntityTypeBuilder<ProjectText> builder)
    {
        builder.ToTable("project_texts", "speech");
        builder.Property(t => t.Name).HasMaxLength(60);
        // Without it a text merged in one tab and voiced in another would be lost or voiced with old words.
        builder.Property<uint>("Version").IsRowVersion();
        builder.HasIndex(t => new { t.ProjectId, t.CreatedAt });
        builder.HasOne<Project>().WithMany().HasForeignKey(t => t.ProjectId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class WalletConfiguration : IEntityTypeConfiguration<Wallet>
{
    public void Configure(EntityTypeBuilder<Wallet> builder)
    {
        builder.ToTable("wallets", "billing");
        builder.HasKey(w => w.UserId);
    }
}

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

internal sealed class PaymentOrderConfiguration : IEntityTypeConfiguration<PaymentOrder>
{
    public void Configure(EntityTypeBuilder<PaymentOrder> builder)
    {
        builder.ToTable("orders", "billing");
        builder.Property(o => o.PackageId).HasMaxLength(50);
        builder.Property(o => o.Price).HasPrecision(12, 2);
        builder.Property(o => o.Currency).HasMaxLength(3);
        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(o => o.CheckoutId).HasMaxLength(100);
        builder.HasIndex(o => o.UserId);
    }
}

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
        builder.HasIndex(e => e.CreatedAt);
        builder.HasIndex(e => e.UserId);
        builder.HasIndex(e => e.IpAddress);
        builder.HasIndex(e => e.Country);
    }
}
