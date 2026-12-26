using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application.Identity;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Api.Contracts;

public sealed record IssuedKey(KeyInfo Key, string Secret, string? WebhookSecret);
