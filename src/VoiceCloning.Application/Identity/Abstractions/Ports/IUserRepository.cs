using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Identity;

public interface IUserRepository : IUserReader
{
    Task<User?> FindByGoogleSubjectAsync(string subject, CancellationToken ct);
    Task<User?> FindByTelegramIdAsync(long telegramId, CancellationToken ct);
    Task<IReadOnlyList<Guid>> FindGuestsCreatedBeforeAsync(DateTimeOffset moment, int limit, CancellationToken ct);
    /// <summary>Always asks the database, because the person may have signed in since the user was loaded.</summary>
    Task<bool> IsGuestAsync(Guid id, CancellationToken ct);
    void Add(User user);
    Task DeleteAsync(Guid id, CancellationToken ct);
}
