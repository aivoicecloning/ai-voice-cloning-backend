using VoiceCloning.Application.Billing;

namespace VoiceCloning.Application.Voices;

public sealed record TrainingAccess(bool Included, IReadOnlyList<Guid> ActiveVoiceIds);
