using Microsoft.Extensions.Logging.Abstractions;
using VoiceCloning.Application.Analytics;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Speech;
using VoiceCloning.Domain.Speech;

namespace VoiceCloning.Tests.Unit;

public sealed class SpeechOrderingTests
{
    private static readonly CreateSpeechCommand Command = new(Guid.NewGuid(), "hello", "en", false, null);

    [Theory]
    [InlineData(LedgerResult.InsufficientFunds, "insufficient_tokens")]
    [InlineData(LedgerResult.KeyLimitExceeded, "api_key_token_limit")]
    public async Task Rejected_charge_never_saves_or_publishes(LedgerResult result, string code)
    {
        var trace = new OrderTrace { Charge = result };
        var error = await Assert.ThrowsAsync<AppException>(() => trace.CreateAsync());
        Assert.Equal(code, error.Code);
        Assert.Equal(["capacity", "prepare", "charge"], trace.Calls);
    }

    [Fact]
    public async Task Concurrent_write_refunds_the_same_job_before_reporting_conflict()
    {
        var trace = new OrderTrace { Conflict = true };
        var error = await Assert.ThrowsAsync<AppException>(() => trace.CreateAsync());
        Assert.Equal("too_many_active_jobs", error.Code);
        Assert.Equal(["capacity", "prepare", "charge", "add", "count", "save", "refund"], trace.Calls);
    }

    [Fact]
    public async Task Broker_failure_leaves_a_saved_job_for_recovery_without_a_refund()
    {
        var trace = new OrderTrace { BrokerOffline = true };
        Assert.Same(trace.Job, await trace.CreateAsync());
        Assert.Equal(["capacity", "prepare", "charge", "add", "count", "save", "publish"], trace.Calls);
    }

    private sealed class OrderTrace : ISpeechJobFactory, ISpeechCapacityPolicy, ISpeechBilling,
        ISpeechJobRepository, ISpeechJobPublisher, IUsageRecorder, IUnitOfWork
    {
        public LedgerResult Charge { get; init; } = LedgerResult.Applied;
        public bool Conflict { get; init; }
        public bool BrokerOffline { get; init; }
        public List<string> Calls { get; } = [];
        public SpeechJob Job { get; } = SpeechJob.Create(
            Guid.NewGuid(), ProjectText.Create(Guid.NewGuid(), Command.Text, DateTimeOffset.UnixEpoch),
            Command.VoiceId, "Test", "en", 1, false, Command.Text.Length, DateTimeOffset.UnixEpoch, Guid.NewGuid());

        public Task<SpeechJob> CreateAsync() =>
            new SpeechOrdering(factory: this, capacity: this, wallet: this, jobs: this, publisher: this,
                usage: this, unitOfWork: this, logger: NullLogger<SpeechOrdering>.Instance)
                .CreateAsync(Job.UserId, Command, default);

        public Task RequireFreeSlotAsync(Guid userId, CancellationToken ct)
        {
            Calls.Add("capacity");
            return Task.CompletedTask;
        }

        public Task<SpeechJob> PrepareAsync(Guid userId, CreateSpeechCommand command, CancellationToken ct)
        {
            Calls.Add("prepare");
            return Task.FromResult(Job);
        }

        public Task<LedgerResult> ChargeAsync(Guid userId, Guid jobId, int tokens, Guid? apiKeyId, CancellationToken ct)
        {
            Assert.Equal((Job.UserId, Job.Id, Job.Cost, Job.ApiKeyId), (userId, jobId, tokens, apiKeyId));
            Calls.Add("charge");
            return Task.FromResult(Charge);
        }

        public Task RefundAsync(Guid userId, Guid jobId, Guid? apiKeyId, CancellationToken ct)
        {
            Assert.Equal((Job.UserId, Job.Id, Job.ApiKeyId), (userId, jobId, apiKeyId));
            Assert.False(ct.CanBeCanceled);
            Calls.Add("refund");
            return Task.CompletedTask;
        }

        public void Add(SpeechJob job)
        {
            Assert.Same(Job, job);
            Calls.Add("add");
        }

        public void Add(string name, Guid userId)
        {
            Assert.Equal((AnalyticsTools.SpeechCreated, Job.UserId), (name, userId));
            Calls.Add("count");
        }

        public Task SaveChangesAsync(CancellationToken ct)
        {
            Calls.Add("save");
            return Conflict ? throw new ConcurrentUpdateException() : Task.CompletedTask;
        }

        public Task PublishAsync(SpeechJob job, CancellationToken ct)
        {
            Assert.Same(Job, job);
            Calls.Add("publish");
            return BrokerOffline ? throw new IOException() : Task.CompletedTask;
        }

        public Task<int> CountActiveAsync(Guid userId, CancellationToken ct) => throw new NotSupportedException();
        public Task<int> GetNextNumberAsync(Guid textId, string language, CancellationToken ct) => throw new NotSupportedException();
    }
}
