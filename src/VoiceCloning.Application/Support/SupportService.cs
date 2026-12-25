using Microsoft.Extensions.Logging;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Identity;
using VoiceCloning.Domain.Support;

namespace VoiceCloning.Application.Support;

public interface ISupportRepository
{
    void Add(SupportMessage message);
    void Remove(SupportMessage message);
    Task<SupportMessage?> FindAsync(Guid id, CancellationToken ct);
    Task<int> CountSinceAsync(Guid userId, DateTimeOffset since, CancellationToken ct);
    Task<IReadOnlyList<SupportMessage>> ListOfAsync(Guid userId, CancellationToken ct);
    Task<IReadOnlyList<SupportMessage>> ListNewestAsync(int count, CancellationToken ct);
    Task<IReadOnlyList<SupportMessage>> ListUnannouncedAsync(int count, CancellationToken ct);
}

/// <param name="Email">Needed when the account has none.</param>
public sealed record NewSupportMessage(string Subject, string Text, string? Email, IReadOnlyList<Stream> Images);

public static class SupportLimits
{
    public const int MaxImages = 5;
    public const int MaxImageBytes = 10 * 1024 * 1024;
}

public interface ISupportService
{
    Task SendAsync(User user, NewSupportMessage message, CancellationToken ct);
    Task<IReadOnlyList<SupportMessage>> ListAsync(CancellationToken ct);
    Task<(Stream Content, string Type)> OpenImageAsync(Guid messageId, int index, CancellationToken ct);
}

public interface ISupportCleanup
{
    Task DeleteAllAsync(Guid userId, CancellationToken ct);
}

internal sealed class SupportService(
    ISupportRepository messages, IFileStorage files, IUnitOfWork unitOfWork, TimeProvider clock, ILogger<SupportService> logger)
    : ISupportService, ISupportCleanup
{
    private const int MaxSubjectLength = 150;
    private const int MaxTextLength = 5000;
    private const int MaxPerDay = 10;
    private const int Shown = 200;

    public async Task SendAsync(User user, NewSupportMessage message, CancellationToken ct)
    {
        var (subject, text) = (message.Subject.Trim(), message.Text.Trim());
        if (subject.Length is 0 or > MaxSubjectLength || text.Length is 0 or > MaxTextLength)
        {
            throw AppException.Validation("message_invalid", "A subject and a message are needed.");
        }

        var email = user.Email ?? message.Email?.Trim();
        if (!EmailAddress.IsValid(email))
        {
            throw AppException.Validation("email_invalid", "An email for the answer is needed.");
        }

        var now = clock.GetUtcNow();
        if (await messages.CountSinceAsync(user.Id, now.AddDays(-1), ct) >= MaxPerDay)
        {
            throw new AppException(ErrorKind.Conflict, "support_limit_reached", "Too many messages for one day.");
        }

        var images = await ReadAsync(message.Images, ct);
        var id = Guid.CreateVersion7();
        var keys = images.Select((image, index) => $"support/{user.Id}/{id}-{index}.{image.Extension}").ToList();
        foreach (var (image, key) in images.Zip(keys))
        {
            await files.SaveAsync(key, new MemoryStream(image.Content), ct);
        }

        messages.Add(new SupportMessage(id, user.Id, email!, subject, text, keys, now));
        await unitOfWork.SaveChangesAsync(ct);
        logger.LogInformation("Support message {MessageId} from {UserId}, {Images} images", id, user.Id, keys.Count);
    }

    public Task<IReadOnlyList<SupportMessage>> ListAsync(CancellationToken ct) => messages.ListNewestAsync(Shown, ct);

    public async Task<(Stream Content, string Type)> OpenImageAsync(Guid messageId, int index, CancellationToken ct)
    {
        var key = (await messages.FindAsync(messageId, ct))?.ImageKeys.ElementAtOrDefault(index) ?? throw AppException.NotFound("Image");
        return (await files.OpenReadAsync(key, ct), $"image/{Path.GetExtension(key)[1..]}");
    }

    public async Task DeleteAllAsync(Guid userId, CancellationToken ct)
    {
        foreach (var message in await messages.ListOfAsync(userId, ct))
        {
            foreach (var key in message.ImageKeys)
            {
                await files.DeleteAsync(key, ct);
            }

            messages.Remove(message);
        }

        await unitOfWork.SaveChangesAsync(ct);
    }

    private static async Task<IReadOnlyList<(byte[] Content, string Extension)>> ReadAsync(IReadOnlyList<Stream> images, CancellationToken ct)
    {
        List<(byte[], string)> read = [];
        foreach (var image in images)
        {
            using var content = new MemoryStream();
            if (images.Count <= SupportLimits.MaxImages && image.Length <= SupportLimits.MaxImageBytes)
            {
                await image.CopyToAsync(content, ct);
            }

            var bytes = content.ToArray();
            read.Add((bytes, FindExtension(bytes) ?? throw AppException.Validation("image_invalid", "Up to 5 JPEG, PNG or WebP images of 10 MB.")));
        }

        return read;
    }

    /// <summary>By the content: the name and the type of a file say what the sender wants.</summary>
    private static string? FindExtension(ReadOnlySpan<byte> content) => content switch
    {
        [0xFF, 0xD8, 0xFF, ..] => "jpeg",
        [0x89, (byte)'P', (byte)'N', (byte)'G', ..] => "png",
        [(byte)'R', (byte)'I', (byte)'F', (byte)'F', _, _, _, _, (byte)'W', (byte)'E', (byte)'B', (byte)'P', ..] => "webp",
        _ => null,
    };
}
