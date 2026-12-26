using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Api.Infrastructure;

public interface ICurrentUser
{
    Guid? Id { get; }
    Task<User?> FindAsync(CancellationToken ct);
    Task<User> GetAsync(CancellationToken ct);
    Task<User> GetSignedInAsync(CancellationToken ct);
    Task SignInAsync(User user);
    Task SignOutAsync();
}
