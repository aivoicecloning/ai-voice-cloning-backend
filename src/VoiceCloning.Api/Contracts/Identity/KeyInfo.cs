using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application.Identity;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Api.Contracts;

public sealed record KeyInfo(Guid Id, string Name, string Prefix, bool CanCreate, DateTimeOffset CreatedAt,
    bool CanReadLibrary, bool CanManage, long? TokenLimit, long TokensSpent, long TokensRefunded,
    long Orders, DateTimeOffset? LastUsedAt, string? WebhookUrl)
{
    public static KeyInfo From(ApiKey key) => new(key.Id, key.Name, key.Prefix, key.CanCreate, key.CreatedAt,
        key.CanReadLibrary, key.CanManage, key.TokenLimit, key.TokensSpent, key.TokensRefunded,
        key.Orders, key.LastUsedAt, key.WebhookUrl);
}
