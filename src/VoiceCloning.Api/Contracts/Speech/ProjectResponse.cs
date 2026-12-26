using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Api.Contracts;

public sealed record ProjectResponse(Guid Id, string Name, bool IsDefault)
{
    public static ProjectResponse From(Project project) => new(project.Id, project.Name, project.IsDefault);
}
