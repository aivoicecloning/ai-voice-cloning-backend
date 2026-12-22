using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Identity;

public interface IUserRepository
{
    Task<User?> FindAsync(Guid id, CancellationToken ct);
    Task<User?> FindByGoogleSubjectAsync(string subject, CancellationToken ct);
    Task<IReadOnlyList<Guid>> FindGuestsCreatedBeforeAsync(DateTimeOffset moment, int limit, CancellationToken ct);
    void Add(User user);
    Task DeleteAsync(Guid id, CancellationToken ct);
}

public interface IGoogleTokenVerifier
{
    /// <summary>Returns null when the token is not valid for this application.</summary>
    Task<GoogleIdentity?> VerifyAsync(string idToken, CancellationToken ct);
}

public sealed record GoogleIdentity(string Subject, string Email, string? Name);
