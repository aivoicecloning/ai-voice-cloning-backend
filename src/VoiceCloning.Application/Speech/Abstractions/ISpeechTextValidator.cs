using Microsoft.Extensions.Options;
using VoiceCloning.Application.Common;

namespace VoiceCloning.Application.Speech;

internal interface ISpeechTextValidator
{
    string ValidateText(string text);
}
