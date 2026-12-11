using System.Diagnostics;
using ChargeWidget.Core;

namespace ChargeWidget.Tests.Core;

internal sealed class TempDir : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("chargewidget-tests-").FullName;

    public string File(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose() => Directory.Delete(Path, recursive: true);
}

internal sealed class RecordingSink : INotificationSink
{
    private readonly List<string> _messages = [];

    public IReadOnlyList<string> Messages
    {
        get { lock (_messages) return [.. _messages]; }
    }

    public void Show(string message)
    {
        lock (_messages) _messages.Add(message);
    }
}

/// <summary>Provider whose behaviour a test swaps at will.</summary>
internal sealed class FakeProvider(string name) : IBatteryProvider
{
    private int _reads;

    public string Name => name;

    public volatile Func<CancellationToken, Task<IReadOnlyList<DeviceReading>>> Read =
        _ => Task.FromResult<IReadOnlyList<DeviceReading>>([]);

    public int Reads => Volatile.Read(ref _reads);

    public bool Disposed { get; private set; }

    public event EventHandler? DevicesChanged;

    public void Returns(params DeviceReading[] readings) =>
        Read = _ => Task.FromResult<IReadOnlyList<DeviceReading>>(readings);

    public void Throws(string message) => Read = _ => throw new InvalidOperationException(message);

    public void Hangs() => Read = _ => new TaskCompletionSource<IReadOnlyList<DeviceReading>>().Task;

    public Task<IReadOnlyList<DeviceReading>> ReadAllAsync(CancellationToken ct)
    {
        Interlocked.Increment(ref _reads);
        return Read(ct);
    }

    public void RaiseChanged() => DevicesChanged?.Invoke(this, EventArgs.Empty);

    public void Dispose() => Disposed = true;
}

internal static class Make
{
    public static readonly DateTimeOffset T0 = new(2026, 12, 11, 10, 0, 0, TimeSpan.Zero);

    public static DeviceReading Reading(string id, int? percent, bool connected = true, bool? charging = null,
        string? name = null, DateTimeOffset? at = null) =>
        new(id, name ?? id, DeviceKind.Mouse, connected, percent, charging, at ?? T0, "test");

    public static DeviceState State(int? percent, bool connected = true, bool charging = false, bool hidden = false, string id = "a") =>
        new(id, id, id, DeviceKind.Mouse, connected, percent, charging, T0, hidden);
}

internal static class Eventually
{
    /// <summary>Waits (in real time) for background work to reach a state.</summary>
    public static async Task True(Func<bool> condition, string what)
    {
        var clock = Stopwatch.StartNew();
        while (!condition())
        {
            if (clock.Elapsed > TimeSpan.FromSeconds(5)) Assert.Fail($"Timed out waiting for: {what}");
            await Task.Delay(5);
        }
    }

    /// <summary>Gives background work a chance to do something it should not do.</summary>
    public static Task Settle() => Task.Delay(60);
}
