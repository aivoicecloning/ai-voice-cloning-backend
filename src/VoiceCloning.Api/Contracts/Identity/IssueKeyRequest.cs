using System.ComponentModel.DataAnnotations;

namespace VoiceCloning.Api.Contracts;

public sealed record IssueKeyRequest(
    [Required, MaxLength(60)] string Name, bool CanCreate, bool CanReadLibrary, bool CanManage,
    [Range(1L, long.MaxValue)] long? TokenLimit, [MaxLength(1024)] string? WebhookUrl);
