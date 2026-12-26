using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Identity;

public interface ICurrentApiKey
{
    ApiKey? Key { get; }

    /// <summary>After owner verification, a basic key can read only the work it ordered.</summary>
    bool CanRead(Guid? creatorId) => Key is not { } key || key.CanReadLibrary || key.Id == creatorId;
}
