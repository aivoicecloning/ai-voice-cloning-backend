using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace VoiceCloning.Api.Infrastructure;

/// <summary>
/// Audio never changes under its address, so a browser keeps it for a day, but not for the next person who uses it.
/// </summary>
internal sealed class KeepAudioAttribute : ResponseCacheAttribute
{
    public KeepAudioAttribute()
    {
        Duration = 24 * 60 * 60;
        Location = ResponseCacheLocation.Client;
        VaryByHeader = HeaderNames.Cookie;
    }

    public static EntityTagHeaderValue TagOf(Guid id) => new($"\"{id}\"");
}
