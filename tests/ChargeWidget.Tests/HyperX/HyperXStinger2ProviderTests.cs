using System.IO;
using System.Threading.Channels;
using ChargeWidget.Core;
using ChargeWidget.Platform.Hid;
using ChargeWidget.Providers.HyperX;
using ChargeWidget.Tests.Core;
using Microsoft.Extensions.Time.Testing;

namespace ChargeWidget.Tests.HyperX;

/// <summary>
/// PLAN P4.1–P4.4: the provider against a fake dongle that behaves like the captured one
/// (docs/stinger2-protocol.md §3–§5). The fake clock drives the 1 s reply timeouts.
/// </summary>
public sealed class HyperXStinger2ProviderTests : IDisposable
{
    private const string Battery90 = "06 FF BB 02 00 0F B4 5A 00 00 00 00 00 00 00 00 00 7F 00 00";
    private const string NotCharging = "06 FF BB 03 00 00 00 00 00 00 00 00 00 00 00 00 00 7F 00 00";
    private const string Charging = "06 FF BB 03 01 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00";
    private const string PushOff = "06 FF BB 01 03 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00";
    private const string PushOn = "06 FF BB 01 01 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00";
    private const string Unknown20 = "06 FF BB 20 01 01 00 00 00 00 00 00 00 00 00 00 00 00 00 00";

    private readonly FakeTimeProvider _time = new(Make.T0);
    private readonly List<FakeDongle> _opened = [];
    private readonly HyperXStinger2Provider _provider;
    private FakeDongle? _plugged = FakeDongle.HeadsetOn();
    private Action? _dongleChanged;
    private bool _watchDisposed;
    private int _events;

    public HyperXStinger2ProviderTests()
    {
        _provider = new HyperXStinger2Provider(Open, Watch, _time);
        _provider.DevicesChanged += (_, _) => Interlocked.Increment(ref _events);
    }

    private OpenedDongle? Open()
    {
        if (_plugged is not { } dongle) return null;
        lock (_opened) _opened.Add(dongle);
        return new OpenedDongle(dongle, "HyperX Cloud Stinger 2 Wireless");
    }

    private IDisposable Watch(Action onChange)
    {
        _dongleChanged = onChange;
        return new Disposable(() => _watchDisposed = true);
    }

    private int Events => Volatile.Read(ref _events);

    public void Dispose()
    {
        _provider.Dispose();
        // Hardware-safety rule (SPEC §5.2): only "06 FF BB 02" and "06 FF BB 03" are ever written.
        foreach (var dongle in _opened)
            Assert.All(dongle.Writes, w => Assert.True(w is [0x06, 0xFF, 0xBB, 0x02 or 0x03], Convert.ToHexString(w)));
    }

    /// <summary>Lets the next <paramref name="count"/> unanswered requests time out, one at a time.</summary>
    private async Task<IReadOnlyList<DeviceReading>> ReadWithTimeouts(FakeDongle dongle, params int[] timeoutAfterWrite)
    {
        var read = _provider.ReadAllAsync(CancellationToken.None);
        foreach (int writes in timeoutAfterWrite)
        {
            await Eventually.True(() => dongle.Writes.Count >= writes, $"request #{writes} written");
            await Eventually.Settle(); // the request is now waiting on its timeout
            _time.Advance(Stinger2Protocol.ReplyTimeout);
        }
        return await read;
    }

    [Fact]
    public async Task HeadsetOn_ReadsPercentAndCharging()
    {
        var r = Assert.Single(await _provider.ReadAllAsync(CancellationToken.None));

        Assert.Equal(HyperXStinger2Provider.DeviceId, r.Id);
        Assert.Equal("HyperX Cloud Stinger 2 Wireless", r.DefaultName);
        Assert.Equal(DeviceKind.Headset, r.Kind);
        Assert.True(r.IsConnected);
        Assert.Equal(90, r.Percent);
        Assert.False(r.IsCharging);
        Assert.Equal("hyperx-hid", r.Source);
        Assert.Equal(_time.GetLocalNow(), r.Timestamp);
        Assert.Equal([0x02, 0x03], _plugged!.Commands);
    }

    [Fact]
    public async Task Charging_IsReportedOnlyFromTheChargingReply()
    {
        _plugged!.Respond = cmd => cmd == 0x02 ? [Battery90] : [Charging];
        Assert.True(Assert.Single(await _provider.ReadAllAsync(CancellationToken.None)).IsCharging);
    }

    [Fact]
    public async Task DongleAbsent_GivesNoReading()
    {
        _plugged = null;
        Assert.Empty(await _provider.ReadAllAsync(CancellationToken.None));
    }

    [Fact]
    public async Task HeadsetOff_NoReplyToTwoBatteryQueries_IsDisconnected()
    {
        var dongle = _plugged!;
        dongle.Respond = _ => [];

        var r = Assert.Single(await ReadWithTimeouts(dongle, 1, 2));

        Assert.False(r.IsConnected);
        Assert.Null(r.Percent);
        Assert.Null(r.IsCharging);
        Assert.Equal([0x02, 0x02], dongle.Commands); // the charging query is skipped
    }

    [Fact]
    public async Task LostBatteryReply_IsRetriedOnce() // capture 2026-12-09 15:48:22: one reply missing
    {
        var dongle = _plugged!;
        int batteryQueries = 0;
        dongle.Respond = cmd => cmd switch
        {
            0x02 => ++batteryQueries == 1 ? [] : [Battery90],
            _ => [NotCharging],
        };

        var r = Assert.Single(await ReadWithTimeouts(dongle, 1));

        Assert.True(r.IsConnected);
        Assert.Equal(90, r.Percent);
    }

    [Fact]
    public async Task UnansweredChargingQuery_LeavesChargingUnknown()
    {
        var dongle = _plugged!;
        dongle.Respond = cmd => cmd == 0x02 ? [Battery90] : [];

        var r = Assert.Single(await ReadWithTimeouts(dongle, 2));

        Assert.True(r.IsConnected);
        Assert.Equal(90, r.Percent);
        Assert.Null(r.IsCharging);
    }

    [Fact]
    public async Task OtherTraffic_WhileWaiting_IsNotMistakenForTheReply()
    {
        // NGENUITY's charging reply (charging!) and an unknown frame arrive before our battery reply.
        _plugged!.Respond = cmd => cmd == 0x02 ? [Charging, Unknown20, "64 03", Battery90] : [NotCharging];

        var r = Assert.Single(await _provider.ReadAllAsync(CancellationToken.None));

        Assert.Equal(90, r.Percent);
        Assert.False(r.IsCharging);
    }

    [Fact]
    public async Task ConnectionPushes_RaiseDevicesChanged_OtherFramesDoNot()
    {
        await _provider.ReadAllAsync(CancellationToken.None); // opens the session and its read loop

        _plugged!.Push(PushOff);
        await Eventually.True(() => Events == 1, "event after 'off' push");
        _plugged.Push(PushOn);
        await Eventually.True(() => Events == 2, "event after 'on' push");

        _plugged.Push(Unknown20);
        _plugged.Push(Battery90); // a reply nobody asked for (NGENUITY's)
        await Eventually.Settle();
        Assert.Equal(2, Events);
    }

    [Fact]
    public async Task DonglePlugNotification_RaisesDevicesChanged()
    {
        Assert.NotNull(_dongleChanged);
        _dongleChanged!();
        Assert.Equal(1, Events);
    }

    [Fact]
    public async Task DongleUnplugged_IsAbsent_ThenReopenedWhenBack()
    {
        var first = _plugged!;
        Assert.True(Assert.Single(await _provider.ReadAllAsync(CancellationToken.None)).IsConnected);

        _time.Advance(HyperXStinger2Provider.MinSessionAgeForFailureEvent);
        first.Unplug();
        _plugged = null;
        await Eventually.True(() => Events == 1, "event when the read loop sees the unplug");

        Assert.Empty(await _provider.ReadAllAsync(CancellationToken.None));
        Assert.True(first.Disposed);

        _plugged = FakeDongle.HeadsetOn();
        Assert.Equal(90, Assert.Single(await _provider.ReadAllAsync(CancellationToken.None)).Percent);
        Assert.Equal(2, _opened.Count);
    }

    [Fact]
    public async Task SessionThatFailsRightAfterOpening_DoesNotRaiseEvents() // no tight re-open loop
    {
        await _provider.ReadAllAsync(CancellationToken.None);
        _plugged!.Unplug();
        await Eventually.Settle();

        Assert.Equal(0, Events);
        Assert.Empty(await _provider.ReadAllAsync(CancellationToken.None));
    }

    [Fact]
    public async Task ReadLoopBug_IsAProviderFailure_NotAnAbsentDongle()
    {
        await _provider.ReadAllAsync(CancellationToken.None);
        _plugged!.Break(new NotSupportedException("bug"));
        await Eventually.Settle();

        await Assert.ThrowsAsync<InvalidOperationException>(() => _provider.ReadAllAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Dispose_ClosesTheDongleAndTheWatch()
    {
        await _provider.ReadAllAsync(CancellationToken.None);
        _provider.Dispose();

        Assert.True(_plugged!.Disposed);
        Assert.True(_watchDisposed);
        await Assert.ThrowsAsync<ObjectDisposedException>(() => _provider.ReadAllAsync(CancellationToken.None));
    }

    private sealed class Disposable(Action onDispose) : IDisposable
    {
        public void Dispose() => onDispose();
    }
}

/// <summary>A dongle's control collection: answers requests through <see cref="Respond"/>, and can push or be unplugged.</summary>
internal sealed class FakeDongle : IHidReportChannel
{
    private readonly Channel<byte[]> _input = Channel.CreateUnbounded<byte[]>();
    private readonly List<byte[]> _writes = [];
    private volatile Exception? _broken;

    public static FakeDongle HeadsetOn() => new()
    {
        Respond = cmd => cmd switch
        {
            0x02 => ["06 FF BB 02 00 0F B4 5A 00 00 00 00 00 00 00 00 00 7F 00 00"],
            0x03 => ["06 FF BB 03 00 00 00 00 00 00 00 00 00 00 00 00 00 7F 00 00"],
            _ => [],
        },
    };

    /// <summary>Input reports (hex) sent back for a request with this command byte; empty = silence.</summary>
    public Func<byte, string[]> Respond { get; set; } = _ => [];

    public IReadOnlyList<byte[]> Writes
    {
        get { lock (_writes) return [.. _writes]; }
    }

    public IReadOnlyList<byte> Commands => [.. Writes.Select(w => w[3])];

    public bool Disposed { get; private set; }

    public Task WriteAsync(ReadOnlyMemory<byte> report, CancellationToken ct)
    {
        if (_broken is IOException unplugged) return Task.FromException(unplugged); // a read-side bug leaves writes working
        lock (_writes) _writes.Add(report.ToArray());
        foreach (var reply in Respond(report.Span[3])) Push(reply);
        return Task.CompletedTask;
    }

    public async Task<byte[]> ReadAsync(CancellationToken ct)
    {
        try
        {
            return await _input.Reader.ReadAsync(ct);
        }
        catch (ChannelClosedException)
        {
            throw _broken ?? new IOException("closed");
        }
    }

    public void Push(string hex) => _input.Writer.TryWrite(Stinger2ProtocolTests.Hex(hex));

    public void Unplug() => Break(new IOException("The device is not connected."));

    public void Break(Exception error)
    {
        _broken = error;
        _input.Writer.TryComplete();
    }

    public void Dispose()
    {
        Disposed = true;
        _input.Writer.TryComplete();
    }
}
