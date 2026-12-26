using System.Globalization;
using VoiceCloning.Application.Speech;

namespace VoiceCloning.Api.Contracts;

/// <param name="Version">
/// Another one after every change of the texts or the recordings. An app that keeps them loads them again only then.
/// </param>
public sealed record ProjectInListResponse(Guid Id, string Name, bool IsDefault, string Version)
{
    public static ProjectInListResponse From(ProjectInList item) => new(
        item.Project.Id, item.Project.Name, item.Project.IsDefault,
        item.Version.ToString(CultureInfo.InvariantCulture));
}
