namespace VoiceCloning.Application.Identity;

public interface IUserDataEraser
{
    Task EraseAsync(Guid userId, CancellationToken ct);
}
