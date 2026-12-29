using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using ChargeWidget.Core;
using ChargeWidget.Platform;
using ChargeWidget.Settings;

namespace ChargeWidget.UI;

internal sealed class RelayCommand(Action execute) : ICommand
{
    public event EventHandler? CanExecuteChanged
    {
        add { }
        remove { }
    }

    public bool CanExecute(object? parameter) => true;

    public void Execute(object? parameter) => execute();
}

/// <summary>
/// The Settings window (SPEC §4.5). Every change applies at once (no Save button). Rows cover every device that
/// has reported a battery, hidden ones included, and update in place.
/// </summary>
internal sealed class SettingsViewModel : ObservableObject, IDisposable
{
    public const string EmptyText = "No devices yet. A device appears here once it has reported a battery.";

    private readonly DeviceRegistry _registry;
    private readonly SettingsStore _settings;
    private readonly Func<string, bool> _forget;
    private readonly IStartupSetting _startup;
    private readonly Action<Action> _post;
    private Visibility _emptyVisibility = Visibility.Collapsed;
    private int _threshold;
    private bool _notificationsEnabled;
    private bool _startWithWindows;

    /// <param name="forget">Removes a disconnected device from the cache (SPEC §4.5).</param>
    /// <param name="post">Runs an action on the UI thread (events arrive on any thread).</param>
    public SettingsViewModel(DeviceRegistry registry, SettingsStore settings, Func<string, bool> forget, IStartupSetting startup, Action<Action> post)
    {
        _registry = registry;
        _settings = settings;
        _forget = forget;
        _startup = startup;
        _post = post;
        _registry.Changed += OnRegistryChanged;
        _settings.Changed += OnOtherChanged;
        _startup.Changed += OnOtherChanged;
        Refresh();
    }

    public ObservableCollection<SettingsDeviceViewModel> Devices { get; } = [];

    public Visibility EmptyVisibility { get => _emptyVisibility; private set => Set(ref _emptyVisibility, value); }

    // double: the slider's Minimum/Maximum are double, and XAML does not convert a boxed int.
    public static double MinThreshold => AppSettings.MinThreshold;

    public static double MaxThreshold => AppSettings.MaxThreshold;

    /// <summary>5–50 % (SPEC §4.5).</summary>
    public int Threshold
    {
        get => _threshold;
        set
        {
            Set(ref _threshold, value);
            OnPropertyChanged(nameof(ThresholdText));
            _settings.SetThreshold(value);
        }
    }

    public string ThresholdText => $"{_threshold}%";

    public bool NotificationsEnabled
    {
        get => _notificationsEnabled;
        set
        {
            Set(ref _notificationsEnabled, value);
            _settings.SetNotificationsEnabled(value);
        }
    }

    /// <summary>Mirrors the context menu's item (SPEC §4.5).</summary>
    public bool StartWithWindows
    {
        get => _startWithWindows;
        set
        {
            Set(ref _startWithWindows, value);
            _startup.SetEnabled(value);
        }
    }

    public void Refresh()
    {
        var current = _settings.Current;
        Set(ref _threshold, current.LowBatteryThreshold, nameof(Threshold));
        OnPropertyChanged(nameof(ThresholdText));
        Set(ref _notificationsEnabled, current.NotificationsEnabled, nameof(NotificationsEnabled));
        Set(ref _startWithWindows, _startup.IsEnabled, nameof(StartWithWindows));

        var all = _registry.All;
        var now = DateTimeOffset.Now;
        var wanted = all.Select(d => d.Id).ToHashSet(StringComparer.Ordinal);
        for (int i = Devices.Count - 1; i >= 0; i--)
            if (!wanted.Contains(Devices[i].Id)) Devices.RemoveAt(i);
        for (int i = 0; i < all.Count; i++)
        {
            var d = all[i];
            int at = -1;
            for (int j = i; j < Devices.Count; j++)
                if (Devices[j].Id == d.Id) { at = j; break; }
            if (at < 0) Devices.Insert(i, new SettingsDeviceViewModel(d.Id, _settings, _forget));
            else if (at != i) Devices.Move(at, i);
            Devices[i].Update(d, current.PrefsFor(d.Id).CustomName is not null, now);
        }
        EmptyVisibility = all.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnRegistryChanged(object? sender, IReadOnlyList<DeviceChange> e) => _post(Refresh);

    private void OnOtherChanged(object? sender, EventArgs e) => _post(Refresh);

    public void Dispose()
    {
        _registry.Changed -= OnRegistryChanged;
        _settings.Changed -= OnOtherChanged;
        _startup.Changed -= OnOtherChanged;
    }
}

/// <summary>One device in the Settings list: visibility, display name with reset, forget (SPEC §4.5).</summary>
internal sealed class SettingsDeviceViewModel : ObservableObject
{
    private readonly SettingsStore _settings;
    private readonly Func<string, bool> _forget;
    private string _glyph = "";
    private string _defaultName = "";
    private string _displayName = "";
    private bool _isVisible = true;
    private bool _canReset;
    private bool _canForget;
    private string _statusText = "";

    public SettingsDeviceViewModel(string id, SettingsStore settings, Func<string, bool> forget)
    {
        Id = id;
        _settings = settings;
        _forget = forget;
        ResetName = new RelayCommand(() => _settings.SetCustomName(Id, null));
        Forget = new RelayCommand(() => _forget(Id));
    }

    public string Id { get; }

    public string Glyph { get => _glyph; private set => Set(ref _glyph, value); }

    public string DefaultName { get => _defaultName; private set => Set(ref _defaultName, value); }

    /// <summary>
    /// The text box. Committed on Enter or when focus leaves (the view's binding decides when). A blank name, or the
    /// device's own name, clears the custom name.
    /// </summary>
    public string DisplayName
    {
        get => _displayName;
        set
        {
            var name = string.IsNullOrWhiteSpace(value) || value.Trim() == DefaultName ? null : value.Trim();
            _settings.SetCustomName(Id, name);
            // Show what was stored (e.g. the default name after a blank entry) even if the store raised nothing.
            Set(ref _displayName, name ?? DefaultName);
        }
    }

    /// <summary>Unchecked = hidden from the flyout, the tooltip and notifications (SPEC §4.5).</summary>
    public bool IsVisible
    {
        get => _isVisible;
        set
        {
            Set(ref _isVisible, value);
            _settings.SetHidden(Id, !value);
        }
    }

    public bool CanReset { get => _canReset; private set => Set(ref _canReset, value); }

    /// <summary>Only disconnected devices can be forgotten (SPEC §4.5).</summary>
    public bool CanForget { get => _canForget; private set => Set(ref _canForget, value); }

    public string StatusText { get => _statusText; private set => Set(ref _statusText, value); }

    public ICommand ResetName { get; }

    public ICommand Forget { get; }

    public void Update(DeviceState d, bool hasCustomName, DateTimeOffset now)
    {
        Glyph = UiText.Glyph(d.Kind);
        DefaultName = d.DefaultName;
        Set(ref _displayName, d.DisplayName, nameof(DisplayName));
        Set(ref _isVisible, !d.IsHidden, nameof(IsVisible));
        CanReset = hasCustomName;
        CanForget = !d.IsConnected;
        StatusText = d.IsConnected
            ? $"Connected · {(d.Percent is int p ? $"{p}%" : "battery unknown")}"
            : $"Disconnected · {UiText.Percent(d.Percent)} · {UiText.LastSeen(d.LastSeen, now)}";
    }
}
