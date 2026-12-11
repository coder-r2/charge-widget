namespace ChargeWidget.Core;

/// <summary>
/// Decides when providers are read (SPEC §7.4) and isolates them from each other (SPEC §6.2): each has its own
/// <see cref="Worker"/>, at most one read in flight, and a timeout. Requests made during a read are coalesced.
/// </summary>
internal sealed class RefreshScheduler : IDisposable
{
    public static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(60);
    public static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(5);

    /// <summary>Minimum spacing of user-triggered reads.</summary>
    public static readonly TimeSpan ManualGap = TimeSpan.FromSeconds(2);

    /// <summary>Minimum spacing of provider-event reads: absorbs event bursts, still feels immediate.</summary>
    public static readonly TimeSpan EventGap = TimeSpan.FromMilliseconds(250);

    /// <summary>Consecutive failures after which a provider's devices are shown as disconnected (SPEC §7.5).</summary>
    public const int FailuresBeforeUnavailable = 3;

    private readonly Action<IBatteryProvider, IReadOnlyList<DeviceReading>> _onRead;
    private readonly Action<IBatteryProvider> _onUnavailable;
    private readonly TimeProvider _time;
    private readonly CancellationTokenSource _stop = new();
    private readonly List<Worker> _workers;
    private ITimer? _poll;

    /// <param name="onRead">Called on a pool thread after each successful read, one at a time per provider.</param>
    /// <param name="onUnavailable">Called on a pool thread when a provider has failed repeatedly.</param>
    public RefreshScheduler(
        IEnumerable<IBatteryProvider> providers,
        Action<IBatteryProvider, IReadOnlyList<DeviceReading>> onRead,
        Action<IBatteryProvider> onUnavailable,
        TimeProvider? time = null)
    {
        _onRead = onRead;
        _onUnavailable = onUnavailable;
        _time = time ?? TimeProvider.System;
        _workers = [.. providers.Select(p => new Worker(this, p))];
    }

    /// <summary>Reads everything now, then every <see cref="PollInterval"/> and whenever a provider reports a change.</summary>
    public void Start()
    {
        foreach (var worker in _workers) worker.Subscribe();
        _poll = _time.CreateTimer(_ => RequestAll(TimeSpan.Zero), null, TimeSpan.Zero, PollInterval);
    }

    /// <summary>Flyout opened, refresh button, or resume from sleep.</summary>
    public void RefreshNow() => RequestAll(ManualGap);

    private void RequestAll(TimeSpan minGap)
    {
        foreach (var worker in _workers) worker.Request(minGap);
    }

    public void Dispose()
    {
        if (_stop.IsCancellationRequested) return;
        _poll?.Dispose();
        _stop.Cancel();
        foreach (var worker in _workers) worker.Dispose();
    }

    private sealed class Worker : IDisposable
    {
        private readonly RefreshScheduler _owner;
        private readonly IBatteryProvider _provider;
        private readonly ITimer _delay;
        private readonly object _gate = new();

        // Guarded by _gate.
        private bool _running;
        private long? _lastStart;
        private long? _delayEnds;
        private TimeSpan? _queued;

        // Used only by RunAsync, which never overlaps itself.
        private int _failures;
        private Task? _abandoned;

        public Worker(RefreshScheduler owner, IBatteryProvider provider)
        {
            _owner = owner;
            _provider = provider;
            _delay = owner._time.CreateTimer(_ => OnDelayElapsed(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }

        public void Subscribe()
        {
            try
            {
                _provider.DevicesChanged += OnDevicesChanged;
            }
            catch (Exception ex)
            {
                // Without change events the provider is still polled.
                Log.Error($"{_provider.Name}: cannot watch for changes", ex);
            }
        }

        /// <summary>Asks for a read that starts at least <paramref name="minGap"/> after the previous one started.</summary>
        public void Request(TimeSpan minGap)
        {
            lock (_gate)
            {
                if (_owner._stop.IsCancellationRequested) return;
                if (_running)
                {
                    _queued = _queued is TimeSpan q && q < minGap ? q : minGap;
                    return;
                }

                var wait = _lastStart is long last ? minGap - _owner._time.GetElapsedTime(last) : TimeSpan.Zero;
                if (wait <= TimeSpan.Zero)
                {
                    Begin();
                    return;
                }

                long ends = _owner._time.GetTimestamp() + (long)(wait.TotalSeconds * _owner._time.TimestampFrequency);
                if (_delayEnds <= ends) return; // an earlier read is already scheduled
                _delayEnds = ends;
                _delay.Change(wait, Timeout.InfiniteTimeSpan);
            }
        }

        private void OnDevicesChanged(object? sender, EventArgs e) => Request(EventGap);

        private void OnDelayElapsed()
        {
            lock (_gate)
            {
                // Null means the delay was overtaken by another read.
                if (_delayEnds is null || _owner._stop.IsCancellationRequested) return;
                if (_running) _queued = TimeSpan.Zero;
                else Begin();
            }
        }

        private void Begin()
        {
            _running = true;
            _delayEnds = null;
            _lastStart = _owner._time.GetTimestamp();
            _ = Task.Run(RunAsync);
        }

        private async Task RunAsync()
        {
            try
            {
                var readings = await ReadAsync().ConfigureAwait(false);
                _failures = 0;
                if (!_owner._stop.IsCancellationRequested) _owner._onRead(_provider, readings);
            }
            catch (Exception) when (_owner._stop.IsCancellationRequested)
            {
                // Shutting down.
            }
            catch (Exception ex)
            {
                OnFailed(ex);
            }

            TimeSpan? again;
            lock (_gate)
            {
                _running = false;
                again = _queued;
                _queued = null;
            }
            if (again is TimeSpan gap) Request(gap);
        }

        private async Task<IReadOnlyList<DeviceReading>> ReadAsync()
        {
            // A provider that ignored its timeout may still be stuck: don't pile up more threads behind it.
            if (_abandoned is { IsCompleted: false }) throw new TimeoutException("The previous read is still stuck.");
            _abandoned = null;

            var cts = CancellationTokenSource.CreateLinkedTokenSource(_owner._stop.Token);
            var read = Task.Run(() => _provider.ReadAllAsync(cts.Token), cts.Token);
            try
            {
                return await read.WaitAsync(ReadTimeout, _owner._time, _owner._stop.Token).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                _abandoned = read;
                await cts.CancelAsync().ConfigureAwait(false);
                throw new TimeoutException($"No answer within {ReadTimeout.TotalSeconds:0} s.");
            }
            finally
            {
                // Dispose only after the read ends (it may outlive us), and observe its exception.
                _ = read.ContinueWith(t => { _ = t.Exception; cts.Dispose(); }, TaskScheduler.Default);
            }
        }

        private void OnFailed(Exception ex)
        {
            _failures++;
            Log.Warn($"{_provider.Name}: read failed ({_failures} in a row)", ex);
            if (_failures < FailuresBeforeUnavailable) return;
            try
            {
                _owner._onUnavailable(_provider);
            }
            catch (Exception ex2)
            {
                Log.Error($"{_provider.Name}: cannot mark as unavailable", ex2);
            }
        }

        public void Dispose()
        {
            _provider.DevicesChanged -= OnDevicesChanged;
            _delay.Dispose();
        }
    }
}
