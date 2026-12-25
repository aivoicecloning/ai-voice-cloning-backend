using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VoiceCloning.Api.Contracts;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application.Identity;
using VoiceCloning.Application.Speech;

namespace VoiceCloning.Api.Controllers;

[Tags("Developer")]
public sealed class DeveloperProjectsController(
    ICurrentApiKey apiKeys, IProjectService projects)
    : DeveloperEndpoint(apiKeys)
{
    [HttpGet("projects")]
    public async Task<IEnumerable<ProjectResponse>> Projects(CancellationToken ct) =>
        (await projects.ListAsync(Owner, ct)).Select(item => ProjectResponse.From(item.Project));

    [HttpPost("projects")]
    [Tags("DeveloperLibrary")]
    [Authorize(Policy = Policies.Manage)]
    public async Task<ProjectResponse> CreateProject(NameRequest request, CancellationToken ct) =>
        ProjectResponse.From(await projects.CreateAsync(Owner, request.Name, ct));

    [HttpPut("projects/{id:guid}")]
    [Tags("DeveloperLibrary")]
    [Authorize(Policy = Policies.Manage)]
    public async Task<ProjectResponse> RenameProject(Guid id, NameRequest request, CancellationToken ct) =>
        ProjectResponse.From(await projects.RenameAsync(id, Owner, request.Name, ct));

    [HttpDelete("projects/{id:guid}")]
    [Tags("DeveloperLibrary")]
    [Authorize(Policy = Policies.Manage)]
    public async Task<NoContentResult> DeleteProject(Guid id, CancellationToken ct)
    {
        await projects.DeleteAsync(id, Owner, ct);
        return NoContent();
    }
}
