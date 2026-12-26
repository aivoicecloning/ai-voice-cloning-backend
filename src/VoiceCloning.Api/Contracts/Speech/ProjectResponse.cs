using System.ComponentModel.DataAnnotations;
using System.Globalization;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Speech;
using VoiceCloning.Application.Voices;
using VoiceCloning.Domain.Speech;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Api.Contracts;

public sealed record ProjectResponse(Guid Id, string Name, bool IsDefault)
{
    public static ProjectResponse From(Project project) => new(project.Id, project.Name, project.IsDefault);
}
