using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Identity;

public interface IUserReader
{
    Task<User?> FindAsync(Guid id, CancellationToken ct);
}
