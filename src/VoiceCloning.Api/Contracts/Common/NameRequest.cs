using System.ComponentModel.DataAnnotations;

namespace VoiceCloning.Api.Contracts;

/// <summary>For a project, a text or a recording.</summary>
public sealed record NameRequest([Required] string Name);
