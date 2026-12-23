using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace VoiceCloning.Infrastructure.Persistence;

/// <summary>
/// Session keys used to be files. Without taking them over, everybody would be signed out, and guests would lose their
/// voices.
/// </summary>
public sealed class SessionKeyImporter(AppDbContext db, ILogger<SessionKeyImporter> logger)
{
    public async Task ImportAsync(string directory, CancellationToken ct)
    {
        if (!Directory.Exists(directory) || await db.DataProtectionKeys.AnyAsync(ct))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(directory, "key-*.xml"))
        {
            db.DataProtectionKeys.Add(new DataProtectionKey
            {
                FriendlyName = Path.GetFileNameWithoutExtension(file),
                Xml = await File.ReadAllTextAsync(file, ct),
            });
            logger.LogInformation("Imported session key {File}", Path.GetFileName(file));
        }

        await db.SaveChangesAsync(ct);
    }
}
