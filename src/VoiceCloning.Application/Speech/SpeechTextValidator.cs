using Microsoft.Extensions.Options;
using VoiceCloning.Application.Common;

namespace VoiceCloning.Application.Speech;

internal interface ISpeechTextValidator
{
    string ValidateText(string text);
}

internal sealed class SpeechTextValidator(IOptions<SpeechOptions> options) : ISpeechTextValidator
{
    private int MaxCharacters => options.Value.MaxCharacters;

    /// <summary>Returns the text as it will be voiced.</summary>
    public string ValidateText(string text)
    {
        var trimmed = text.Trim();
        if (trimmed.Length == 0)
        {
            throw AppException.Validation("text_empty", "Enter some text.");
        }

        return trimmed.Length <= MaxCharacters
            ? trimmed
            : throw AppException.Validation(
                "text_too_long", $"The text must have at most {MaxCharacters} characters.");
    }
}
