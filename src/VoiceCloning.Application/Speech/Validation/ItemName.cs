using VoiceCloning.Application.Common;

namespace VoiceCloning.Application.Speech;

/// <summary>The name a person gives to a project, a text or a recording.</summary>
internal static class ItemName
{
    public static string ValidateProjectName(string name) => Validate(name, 60);

    public static string Validate(string name, int maxLength)
    {
        var trimmed = name.Trim();
        return trimmed.Length > 0 && trimmed.Length <= maxLength
            ? trimmed
            : throw AppException.Validation("project_name_invalid", $"The name must have 1 to {maxLength} characters.");
    }
}
