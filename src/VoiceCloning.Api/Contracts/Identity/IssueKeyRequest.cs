using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application.Identity;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Api.Contracts;

public sealed record IssueKeyRequest(
    [Required, MaxLength(60)] string Name, bool CanCreate, bool CanReadLibrary, bool CanManage,
    [Range(1L, long.MaxValue)] long? TokenLimit, [MaxLength(1024)] string? WebhookUrl);
