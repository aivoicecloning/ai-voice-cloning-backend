using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Voices;
using VoiceCloning.Infrastructure.Persistence;

namespace VoiceCloning.Infrastructure.Presets;

public sealed class PresetOptions
{
    public const string Section = "Presets";

    /// <summary>A folder with voices.json and the WAV files it names.</summary>
    public string Directory { get; init; } = "presets";
}

/// <summary>Adds the built-in voices that are missing from the database.</summary>
public sealed class PresetVoiceSeeder(
    AppDbContext db, IFileStorage files, IOptions<PresetOptions> options, TimeProvider clock,
    ILogger<PresetVoiceSeeder> logger)
{
    public async Task SeedAsync(CancellationToken ct)
    {
        var manifest = Path.Combine(options.Value.Directory, "voices.json");
        if (!File.Exists(manifest))
        {
            logger.LogWarning("No preset voices: {Manifest} does not exist", manifest);
            return;
        }

        var presets = JsonSerializer.Deserialize<List<Preset>>(
            await File.ReadAllTextAsync(manifest, ct), JsonSerializerOptions.Web) ?? [];
        var existing = await db.Voices.Where(v => v.OwnerId == null).Select(v => v.Id).ToListAsync(ct);
        foreach (var preset in presets.Where(p => !existing.Contains(p.Id)))
        {
            var sampleKey = $"presets/{preset.Id}.wav";
            await using (var sample = File.OpenRead(Path.Combine(options.Value.Directory, preset.File)))
            {
                await files.SaveAsync(sampleKey, sample, ct);
            }

            db.Voices.Add(Voice.CreatePreset(
                preset.Id, preset.Name, preset.Language, sampleKey, preset.Transcript, clock.GetUtcNow()));
            logger.LogInformation("Added preset voice {Name} ({Language})", preset.Name, preset.Language);
        }

        await db.SaveChangesAsync(ct);
    }

    private sealed record Preset(Guid Id, string Name, string Language, string File, string? Transcript);
}
