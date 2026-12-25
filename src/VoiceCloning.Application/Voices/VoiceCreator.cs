using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Gateway;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Application.Voices;

public sealed record CreateVoiceCommand(
    Guid UserId, string Name, string Language, Stream Recording, string? Transcript, bool ConsentConfirmed);

public interface IVoiceCreator
{
    Task<Voice> CreateAsync(CreateVoiceCommand command, CancellationToken ct);
}

internal sealed class VoiceCreator(
    IVoiceRepository voices, IFileStorage files, IAudioNormalizer normalizer, ILanguageCatalog languages,
    IPlanService plans, IUnitOfWork unitOfWork, IOptions<VoiceOptions> options, TimeProvider clock,
    ILogger<VoiceCreator> logger) : IVoiceCreator
{
    private const int MaxNameLength = 60;
    private const int MaxTranscriptLength = 1000;

    public async Task<Voice> CreateAsync(CreateVoiceCommand command, CancellationToken ct)
    {
        var name = command.Name.Trim();
        var transcript = string.IsNullOrWhiteSpace(command.Transcript) ? null : command.Transcript.Trim();
        await ValidateAsync(command, name, transcript, ct);

        var audio = await NormalizeAsync(command.Recording, ct);
        if (audio.Duration.TotalSeconds < options.Value.MinSampleSeconds)
        {
            throw AppException.Validation(
                "sample_too_short", $"The recording must be at least {options.Value.MinSampleSeconds} seconds long.");
        }

        var id = Guid.CreateVersion7();
        var sampleKey = $"voices/{command.UserId}/{id}.wav";
        await files.SaveAsync(sampleKey, new MemoryStream(audio.Wav), ct);

        var voice = Voice.CreateOwned(
            id, command.UserId, name, command.Language, sampleKey, transcript, clock.GetUtcNow());
        voices.Add(voice);
        await unitOfWork.SaveChangesAsync(ct);
        logger.LogInformation(
            "Voice {VoiceId} created by {UserId}, sample {Seconds:F1}s", id, command.UserId, audio.Duration.TotalSeconds);
        return voice;
    }

    private async Task ValidateAsync(
        CreateVoiceCommand command, string name, string? transcript, CancellationToken ct)
    {
        if (!command.ConsentConfirmed)
        {
            throw AppException.Validation("consent_required", "Confirm that you may use this voice.");
        }

        if (name.Length is 0 or > MaxNameLength)
        {
            throw AppException.Validation("voice_name_invalid", $"The name must have 1 to {MaxNameLength} characters.");
        }

        if (transcript?.Length > MaxTranscriptLength)
        {
            throw AppException.Validation(
                "transcript_too_long", $"The transcript must have at most {MaxTranscriptLength} characters.");
        }

        if (!(await languages.GetAsync(ct)).Languages.Contains(command.Language))
        {
            throw AppException.Validation("language_unsupported", "This language is not supported.");
        }

        if (await voices.CountOwnedAsync(command.UserId, ct) >= (await plans.GetLimitsAsync(command.UserId, ct)).Voices)
        {
            throw new AppException(ErrorKind.Conflict, "voice_limit_reached", "Delete a voice before adding another.");
        }
    }

    private async Task<NormalizedAudio> NormalizeAsync(Stream recording, CancellationToken ct)
    {
        try
        {
            return await normalizer.NormalizeAsync(
                recording, TimeSpan.FromSeconds(options.Value.MaxSampleSeconds), ct);
        }
        catch (InvalidAudioException exception)
        {
            logger.LogInformation("Rejected an unreadable recording: {Reason}", exception.Message);
            throw AppException.Validation("audio_unreadable", "The file is not a readable audio recording.");
        }
    }
}
