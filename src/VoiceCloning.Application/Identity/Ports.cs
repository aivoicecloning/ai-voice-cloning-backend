using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Identity;

public interface IUserReader
{
    Task<User?> FindAsync(Guid id, CancellationToken ct);
}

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

public interface IGoogleTokenVerifier
{
    /// <summary>Returns null when the token is not valid for this application.</summary>
    Task<GoogleIdentity?> VerifyIdTokenAsync(string idToken, CancellationToken ct);

    /// <summary>Returns null when the token is not valid for this application.</summary>
    Task<GoogleIdentity?> VerifyAccessTokenAsync(string accessToken, CancellationToken ct);
}

public sealed record GoogleIdentity(string Subject, string Email, string? Name);

public interface ITelegramTokenVerifier
{
    /// <summary>Returns null when the token is not valid for this application.</summary>
    Task<TelegramIdentity?> VerifyAsync(string idToken, CancellationToken ct);
}

public sealed record TelegramIdentity(long Id, string? Name);
