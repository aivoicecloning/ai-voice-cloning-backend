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

internal sealed class DataProtectionKeyConfiguration : IEntityTypeConfiguration<DataProtectionKey>
{
    public void Configure(EntityTypeBuilder<DataProtectionKey> builder) => builder.ToTable("session_keys", "identity");
}
