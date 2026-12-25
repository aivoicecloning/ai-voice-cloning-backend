using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Gateway;
using VoiceCloning.Domain.Voices;

namespace VoiceCloning.Application.Voices;

public sealed record CreateVoiceCommand(
    Guid UserId, string Name, string Language, Stream Recording, string? Transcript, bool ConsentConfirmed);

public sealed class VoiceService(
    IVoiceRepository voices, IFileStorage files, IAudioNormalizer normalizer, LanguageCatalog languages,
    IPlanService plans, VoiceTrainingService trainings, IUnitOfWork unitOfWork, IOptions<VoiceOptions> options, TimeProvider clock, ILogger<VoiceService> logger)
{
    private const int MaxNameLength = 60;
    private const int MaxTranscriptLength = 1000;

    public Task<IReadOnlyList<Voice>> ListAsync(Guid? userId, string? language, CancellationToken ct) =>
        voices.ListAvailableAsync(userId, language, ct);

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

    public async Task<Voice> GetAvailableAsync(Guid voiceId, Guid? userId, CancellationToken ct)
    {
        var voice = await voices.FindAsync(voiceId, ct);
        return voice is not null && (voice.IsPreset || (userId is { } id && voice.IsAvailableTo(id)))
            ? voice
            : throw AppException.NotFound("Voice");
    }

    public Task<Stream> OpenSampleAsync(Voice voice, CancellationToken ct) => files.OpenReadAsync(voice.SampleKey, ct);

    public async Task DeleteAsync(Guid voiceId, Guid userId, CancellationToken ct)
    {
        var voice = await voices.FindAsync(voiceId, ct);
        if (voice is null || voice.OwnerId != userId)
        {
            throw AppException.NotFound("Voice");
        }

        await DeleteAsync(voice, ct);
    }

    public async Task TransferAllAsync(Guid fromUserId, Guid toUserId, CancellationToken ct)
    {
        foreach (var voice in await voices.ListOwnedAsync(fromUserId, ct))
        {
            voice.TransferTo(toUserId);
        }

        await unitOfWork.SaveChangesAsync(ct);
    }

    public async Task DeleteAllAsync(Guid userId, CancellationToken ct)
    {
        foreach (var voice in await voices.ListOwnedAsync(userId, ct))
        {
            await DeleteAsync(voice, ct);
        }
    }

    private async Task DeleteAsync(Voice voice, CancellationToken ct)
    {
        await trainings.DeleteAllAsync(voice, ct);
        await files.DeleteAsync(voice.SampleKey, ct);
        voices.Remove(voice);
        await unitOfWork.SaveChangesAsync(ct);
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
