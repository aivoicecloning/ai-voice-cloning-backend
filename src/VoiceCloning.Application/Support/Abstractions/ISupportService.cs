using Microsoft.Extensions.Logging;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Identity;
using VoiceCloning.Domain.Support;

namespace VoiceCloning.Application.Support;

public interface ISupportService
{
    Task SendAsync(User user, NewSupportMessage message, CancellationToken ct);
    Task<IReadOnlyList<SupportMessage>> ListAsync(CancellationToken ct);
    Task<(Stream Content, string Type)> OpenImageAsync(Guid messageId, int index, CancellationToken ct);
}
