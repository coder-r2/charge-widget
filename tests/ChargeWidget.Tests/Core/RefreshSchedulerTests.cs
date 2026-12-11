using ChargeWidget.Core;
using Microsoft.Extensions.Time.Testing;

namespace ChargeWidget.Tests.Core;

/// <summary>PLAN P2.5: when providers are read, and that they cannot hurt each other (SPEC §6.2, §7.4, §7.5).</summary>
public sealed class RefreshSchedulerTests : IDisposable
{
    private readonly FakeTimeProvider _time = new(Make.T0);
    private readonly FakeProvider _good = new("good");
    private readonly FakeProvider _bad = new("bad");
    private readonly RefreshScheduler _scheduler;
    private int _goodResults;
    private int _badUnavailable;

    public RefreshSchedulerTests()
    {
        _scheduler = new RefreshScheduler(
            [_bad, _good],
            (p, _) => { if (p == _good) Interlocked.Increment(ref _goodResults); },
            p => { if (p == _bad) Interlocked.Increment(ref _badUnavailable); },
            _time);
    }

    public void Dispose() => _scheduler.Dispose();

    private Task GoodResults(int n) => Eventually.True(() => Volatile.Read(ref _goodResults) == n, $"{n} results (have {_goodResults})");

    private async Task StartAndSettle()
    {
        _scheduler.Start();
        await GoodResults(1);
        await Eventually.Settle();
    }

    [Fact]
    public async Task ReadsAtStart_ThenEveryMinute()
    {
        await StartAndSettle();

        _time.Advance(TimeSpan.FromSeconds(59));
        await Eventually.Settle();
        Assert.Equal(1, _good.Reads);

        _time.Advance(TimeSpan.FromSeconds(1));
        await GoodResults(2);
    }

    [Fact]
    public async Task ManualRefresh_IsSpacedByTwoSeconds_AndCoalesced()
    {
        await StartAndSettle();

        for (int i = 0; i < 5; i++) _scheduler.RefreshNow(); // right after the first read: too early
        _time.Advance(TimeSpan.FromSeconds(1.9));
        await Eventually.Settle();
        Assert.Equal(1, _good.Reads);

        _time.Advance(TimeSpan.FromSeconds(0.2));
        await GoodResults(2);
        _time.Advance(TimeSpan.FromSeconds(10));
        await Eventually.Settle();
        Assert.Equal(2, _good.Reads); // five clicks, one extra read

        _scheduler.RefreshNow(); // long enough ago: immediate
        await GoodResults(3);
    }

    [Fact]
    public async Task ProviderEvent_ReReadsOnlyThatProvider_AndBurstsCoalesce()
    {
        await StartAndSettle();
        _time.Advance(TimeSpan.FromSeconds(5));

        _good.RaiseChanged(); // immediate
        await GoodResults(2);
        await Eventually.Settle();

        for (int i = 0; i < 10; i++) _good.RaiseChanged();
        _time.Advance(TimeSpan.FromSeconds(1));
        await GoodResults(3);
        await Eventually.Settle();

        Assert.Equal(3, _good.Reads);
        Assert.Equal(1, _bad.Reads);
    }

    [Fact]
    public async Task EventDuringRead_TriggersOneMoreRead()
    {
        await StartAndSettle();
        _time.Advance(TimeSpan.FromSeconds(5));

        var slow = new TaskCompletionSource<IReadOnlyList<DeviceReading>>();
        _good.Read = _ => slow.Task;
        _good.RaiseChanged();
        await Eventually.True(() => _good.Reads == 2, "slow read to start");
        _good.RaiseChanged();
        _good.RaiseChanged();

        _good.Returns();
        slow.SetResult([]);
        await GoodResults(2);
        await Eventually.Settle();
        _time.Advance(TimeSpan.FromSeconds(1));
        await GoodResults(3);
        Assert.Equal(3, _good.Reads);
    }

    [Theory]
    [InlineData("throws")]
    [InlineData("hangs")]
    [InlineData("blocks")]
    public async Task BadProvider_DoesNotAffectOthers_AndIsReportedAfterThreeFailures(string how)
    {
        using var unblock = new ManualResetEventSlim();
        if (how == "throws") _bad.Throws("boom");
        else if (how == "hangs") _bad.Hangs();
        else _bad.Read = _ => { unblock.Wait(); return Task.FromResult<IReadOnlyList<DeviceReading>>([]); };

        await StartAndSettle();
        _time.Advance(RefreshScheduler.ReadTimeout); // failure 1
        await Eventually.Settle();
        _time.Advance(TimeSpan.FromSeconds(55));
        await GoodResults(2);
        await Eventually.Settle(); // failure 2
        Assert.Equal(0, Volatile.Read(ref _badUnavailable));

        _time.Advance(TimeSpan.FromSeconds(60));
        await GoodResults(3);
        await Eventually.True(() => Volatile.Read(ref _badUnavailable) == 1, "unavailable after 3 failures");

        // A stuck read must not be piled on with new ones.
        if (how != "throws") Assert.Equal(1, _bad.Reads);
        unblock.Set();
    }

    [Fact]
    public async Task TimedOutProvider_IsCancelled_AndRecovers()
    {
        var cancelled = new TaskCompletionSource();
        _bad.Read = async ct =>
        {
            try
            {
                await Task.Delay(Timeout.Infinite, ct);
            }
            finally
            {
                cancelled.TrySetResult();
            }
            return [];
        };
        await StartAndSettle();

        _time.Advance(RefreshScheduler.ReadTimeout);
        await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await Eventually.Settle();

        _bad.Returns();
        _time.Advance(TimeSpan.FromSeconds(55));
        await Eventually.True(() => _bad.Reads == 2, "a fresh read after the timeout");
    }

    [Fact]
    public async Task AfterDispose_NothingIsRead()
    {
        await StartAndSettle();
        _scheduler.Dispose();

        _time.Advance(TimeSpan.FromMinutes(5));
        _scheduler.RefreshNow();
        _good.RaiseChanged();
        await Eventually.Settle();

        Assert.Equal(1, _good.Reads);
    }
}
