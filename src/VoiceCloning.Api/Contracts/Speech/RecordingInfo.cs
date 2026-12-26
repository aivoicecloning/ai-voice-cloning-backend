using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application.Identity;
using VoiceCloning.Application.Speech;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Api.Contracts;

public sealed record RecordingInfo(Guid Id, SpeechJobStatus Status, string Language, int Cost, string? ErrorCode)
{
    public static RecordingInfo From(SpeechJob job) => new(job.Id, job.Status, job.Language, job.Cost, job.ErrorCode);
}
