using Microsoft.Extensions.Logging;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Identity;
using VoiceCloning.Domain.Support;

namespace VoiceCloning.Application.Support;

/// <param name="Email">Needed when the account has none.</param>
public sealed record NewSupportMessage(string Subject, string Text, string? Email, IReadOnlyList<Stream> Images);
