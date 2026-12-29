using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Infrastructure.Persistence.Configurations;

internal sealed class SpeechHeartbeatConfiguration : IEntityTypeConfiguration<SpeechHeartbeat>
{
    public void Configure(EntityTypeBuilder<SpeechHeartbeat> builder)
    {
        builder.ToTable("job_heartbeats", "speech");
        builder.HasKey(h => h.JobId);
        builder.HasOne<SpeechJob>().WithOne().HasForeignKey<SpeechHeartbeat>(h => h.JobId).OnDelete(DeleteBehavior.Cascade);
    }
}
