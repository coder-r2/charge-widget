using System.IO;
using ChargeWidget.Core;
using ChargeWidget.Platform.Hid;
using static ChargeWidget.Providers.HyperX.Stinger2Protocol;

namespace ChargeWidget.Providers.HyperX;

/// <summary>
/// One open control channel to the dongle (docs/stinger2-protocol.md §2–§5). A continuous read loop sees
/// every input report: replies to our requests, replies to NGENUITY's, and unsolicited connection pushes.
/// Requests go out one at a time and wait for the reply with the same command byte.
/// Once the channel fails (dongle unplugged) the session is dead and the owner opens a new one.
/// </summary>
internal sealed class Stinger2Session : IDisposable
{
    private readonly IHidReportChannel _channel;
    private readonly TimeProvider _time;
    private readonly Action<bool?> _onConnectionPush;
    private readonly Action<Exception> _onFailed;
    private readonly CancellationTokenSource _stop = new();
    private readonly SemaphoreSlim _oneRequest = new(1, 1);
    private readonly object _gate = new();

    // Guarded by _gate.
    private (byte Command, TaskCompletionSource<Frame> Reply)? _pending;
    private Exception? _failure;

    /// <param name="onConnectionPush">A <c>01 &lt;state&gt;</c> push arrived: true/false, or null for an unknown state value.</param>
    /// <param name="onFailed">The channel failed (usually: dongle unplugged). Not called after <see cref="Dispose"/>.</param>
    public Stinger2Session(IHidReportChannel channel, TimeProvider time, Action<bool?> onConnectionPush, Action<Exception> onFailed)
    {
        _channel = channel;
        _time = time;
        _onConnectionPush = onConnectionPush;
        _onFailed = onFailed;
        OpenedAt = time.GetTimestamp();
    }

    /// <summary><see cref="TimeProvider.GetTimestamp"/> when the session was created.</summary>
    public long OpenedAt { get; }

    public bool IsFaulted
    {
        get { lock (_gate) return _failure is not null; }
    }

    public void Start() => _ = Task.Run(ReadLoopAsync);

    /// <summary>
    /// Sends one allow-listed request and waits up to <see cref="ReplyTimeout"/> for its reply.
    /// Null = no reply (headset off, or a lost reply). Throws <see cref="IOException"/> if the channel is gone.
    /// </summary>
    public async Task<Frame?> QueryAsync(Command command, CancellationToken ct)
    {
        await _oneRequest.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var reply = new TaskCompletionSource<Frame>(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (_gate)
            {
                if (_failure is not null) throw Failed(_failure);
                _pending = ((byte)command, reply);
            }
            try
            {
                var request = BuildRequest(command);
                if (Log.IsVerbose) Log.Debug($"hyperx >> {Hex(request)}");
                await _channel.WriteAsync(request, ct).ConfigureAwait(false);
                return await reply.Task.WaitAsync(ReplyTimeout, _time, ct).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                if (Log.IsVerbose) Log.Debug($"hyperx: no reply to {command} within {ReplyTimeout.TotalSeconds:0} s");
                return null;
            }
            finally
            {
                lock (_gate) _pending = null;
            }
        }
        finally
        {
            _oneRequest.Release();
        }
    }

    private async Task ReadLoopAsync()
    {
        try
        {
            while (true)
            {
                var report = await _channel.ReadAsync(_stop.Token).ConfigureAwait(false);
                if (Log.IsVerbose) Log.Debug($"hyperx << {Hex(report)}");
                if (!TryParseFrame(report, out var frame)) continue; // e.g. other report shapes: ignore

                if (frame.Command == ConnectionStatePush)
                {
                    Notify(() => _onConnectionPush(IsConnectedState(frame.Byte4)));
                    continue;
                }

                // Also accepts the reply to the same request sent by NGENUITY: the content is the same.
                lock (_gate)
                {
                    if (_pending is { } p && p.Command == frame.Command) p.Reply.TrySetResult(frame);
                }
            }
        }
        catch (Exception) when (_stop.IsCancellationRequested)
        {
            // Disposed.
        }
        catch (Exception ex)
        {
            TaskCompletionSource<Frame>? pending;
            lock (_gate)
            {
                _failure = ex;
                pending = _pending?.Reply;
            }
            pending?.TrySetException(Failed(ex));
            Notify(() => _onFailed(ex));
        }
    }

    /// <summary>
    /// What a request throws once the read loop has died. Only an I/O error means "dongle gone"; anything else
    /// is a bug and must surface as a provider failure (logged, counted), not as a quietly absent dongle.
    /// </summary>
    private static Exception Failed(Exception cause) => cause is IOException
        ? new IOException("The dongle connection has failed.", cause)
        : new InvalidOperationException("The dongle read loop failed.", cause);

    private static void Notify(Action callback)
    {
        try
        {
            callback();
        }
        catch (Exception ex)
        {
            Log.Error("hyperx: session callback failed", ex);
        }
    }

    internal static string Hex(ReadOnlySpan<byte> bytes) => Convert.ToHexString(bytes) is var h
        ? string.Join(' ', Enumerable.Range(0, h.Length / 2).Select(i => h.Substring(i * 2, 2)))
        : "";

    public void Dispose()
    {
        TaskCompletionSource<Frame>? pending;
        lock (_gate)
        {
            if (_stop.IsCancellationRequested) return;
            _stop.Cancel();
            pending = _pending?.Reply;
        }
        pending?.TrySetException(new ObjectDisposedException(nameof(Stinger2Session)));
        _channel.Dispose();
    }
}
