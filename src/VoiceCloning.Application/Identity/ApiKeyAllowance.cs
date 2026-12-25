using VoiceCloning.Application.Common;

namespace VoiceCloning.Application.Identity;

internal interface IApiKeyAllowance
{
    Task RequireKeyTokensAsync(Guid userId, int cost, CancellationToken ct);
}

internal sealed class ApiKeyAllowance(ICurrentApiKey apiKeys, IApiKeyRepository apiKeyStore) : IApiKeyAllowance
{
    /// <summary>
    /// A batch must not stop after its first recordings when the key limit is already too small. The charge of every
    /// recording is still atomic, because other requests of the same key can spend tokens at the same time.
    /// </summary>
    public async Task RequireKeyTokensAsync(Guid userId, int cost, CancellationToken ct)
    {
        if (apiKeys.Key is not { TokenLimit: { } limit } contextKey)
        {
            return;
        }

        var key = await apiKeyStore.FindByIdAsync(contextKey.Id, ct);
        if (key?.UserId != userId || key.TokensSpent - key.TokensRefunded + cost > limit)
        {
            throw new AppException(
                ErrorKind.PaymentRequired, "api_key_token_limit", "The token limit of this API key is used up.");
        }
    }
}
