using Microsoft.Extensions.Options;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Gateway;
using VoiceCloning.Application.Identity;
using VoiceCloning.Application.Speech;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Tests.Unit;

public sealed class ApplicationTests
{
    [Fact]
    public void Validation_applies_the_limit_after_trimming()
    {
        var validator = new SpeechTextValidator(Options.Create(new SpeechOptions { MaxCharacters = 3 }));
        Assert.Equal("abc", validator.ValidateText(" abc "));
        Assert.Equal("text_empty", Assert.Throws<AppException>(() => validator.ValidateText("  ")).Code);
        Assert.Equal("text_too_long", Assert.Throws<AppException>(() => validator.ValidateText("abcd")).Code);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    public void Key_needs_library_access_to_read_work_created_elsewhere(bool library, bool manage, bool expected)
    {
        var context = new ApiKeyContext();
        ICurrentApiKey current = context;
        var key = ApiKey.Create(Guid.NewGuid(), "test", "prefix", "digest", true, DateTimeOffset.UnixEpoch,
            library, manage, null, null);
        context.Set(key);
        Assert.True(current.CanRead(key.Id));
        Assert.Equal(expected, current.CanRead(null));
        Assert.Equal(expected, current.CanRead(Guid.NewGuid()));
    }

    [Fact]
    public async Task Concurrent_readers_share_one_capability_request_and_expired_data_is_refreshed()
    {
        var clock = new Clock();
        var gateway = new Capabilities();
        using var catalog = new LanguageCatalog(gateway, clock);
        var requests = Enumerable.Range(0, 10).Select(_ => catalog.GetAsync(default)).ToArray();
        gateway.Result.SetResult(new GatewayCapabilities(["en"], ["en"]));
        var results = await Task.WhenAll(requests).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.All(results, value => Assert.Same(results[0], value));
        Assert.Equal(1, gateway.Calls);
        clock.Now = clock.Now.AddMinutes(10);
        await catalog.GetAsync(default);
        Assert.Equal(2, gateway.Calls);
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Capabilities : IGatewayCapabilities
    {
        public int Calls { get; private set; }
        public TaskCompletionSource<GatewayCapabilities> Result { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<GatewayCapabilities> GetCapabilitiesAsync(CancellationToken ct)
        {
            Calls++;
            return Result.Task.WaitAsync(ct);
        }
    }
}
