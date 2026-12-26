using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Identity;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Api.Infrastructure;

public interface ICurrentUser
{
    Guid? Id { get; }
    Task<User?> FindAsync(CancellationToken ct);
    Task<User> GetAsync(CancellationToken ct);
    Task<User> GetSignedInAsync(CancellationToken ct);
    Task SignInAsync(User user);
    Task SignOutAsync();
}
