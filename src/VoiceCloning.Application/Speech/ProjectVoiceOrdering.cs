using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Identity;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Application.Speech;

/// <param name="Again">Also voices the texts that already have recordings.</param>
public sealed record VoiceTextsCommand(
    IReadOnlyList<Guid> TextIds, Guid VoiceId, string? Language, bool AllowExternal, bool Again);

public interface IProjectVoiceOrdering
{
    Task<IReadOnlyList<SpeechJob>> VoiceTextsAsync(
        Guid id, Guid userId, VoiceTextsCommand command, CancellationToken ct);
}

internal sealed class ProjectVoiceOrdering(
    IProjectLookup lookup, ISpeechSubmission speech, ISpeechCapacityPolicy capacity, IWalletReader wallet,
    IPlanService plans, IApiKeyAllowance allowance) : IProjectVoiceOrdering
{
    /// <summary>
    /// Orders a recording for every text. A text is marked as voiced in the same transaction that saves its first
    /// recording, so repeated clicks cannot voice it twice. Nothing starts when the tokens are not enough for all.
    /// </summary>
    public async Task<IReadOnlyList<SpeechJob>> VoiceTextsAsync(
        Guid id, Guid userId, VoiceTextsCommand command, CancellationToken ct)
    {
        var texts = await lookup.FindTextsAsync(id, userId, command.TextIds, ct);
        if (!command.Again && texts.Any(text => text.VoicedAt is not null))
        {
            throw AppException.NotFound("Text");
        }

        if (texts.Count > 1)
        {
            await plans.RequireSeveralTextsAsync(userId, ct);
        }

        await capacity.RequireFreeSlotAsync(userId, ct);
        var cost = texts.Sum(text => text.Text.Length);
        if (await wallet.GetBalanceAsync(userId, ct) < cost)
        {
            throw new AppException(ErrorKind.PaymentRequired, "insufficient_tokens", "Not enough tokens.");
        }

        await allowance.RequireKeyTokensAsync(userId, cost, ct);

        List<SpeechJob> jobs = [];
        foreach (var text in texts)
        {
            var order = new CreateSpeechCommand(
                command.VoiceId, text.Text, command.Language, command.AllowExternal, id, text.Id);
            try
            {
                jobs.Add(await speech.OrderAsync(userId, order, ct));
            }
            catch (ConcurrentUpdateException)
            {
                throw AppException.NotFound("Text");
            }
        }

        return jobs;
    }
}
