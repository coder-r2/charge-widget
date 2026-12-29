using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using ChargeWidget.Core;

namespace ChargeWidget.UI;

internal abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Raises <see cref="PropertyChanged"/> only for a real change, so only changed rows re-render (SPEC §7.4).</summary>
    protected void Set<T>(ref T field, T value, [CallerMemberName] string name = "")
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    protected void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>One flyout row (SPEC §4.2).</summary>
internal sealed class DeviceRowViewModel(string id) : ObservableObject
{
    private string _name = "";
    private string _glyph = "";
    private string _percentText = "";
    private Visibility _chargingVisibility = Visibility.Collapsed;
    private Visibility _barVisibility = Visibility.Collapsed;
    private Visibility _lastSeenVisibility = Visibility.Collapsed;
    private string _lastSeenText = "";
    private double _rowOpacity = 1;
    private BatteryLevel _level;
    private GridLength _fillWidth = new(0, GridUnitType.Star);
    private GridLength _restWidth = new(1, GridUnitType.Star);
    private string _automationName = "";

    /// <summary>Opacity of a disconnected row (SPEC §4.2: ~45%).</summary>
    public const double DisconnectedOpacity = 0.45;

    public string Id => id;

    public string Name { get => _name; private set => Set(ref _name, value); }

    public string Glyph { get => _glyph; private set => Set(ref _glyph, value); }

    public string PercentText { get => _percentText; private set => Set(ref _percentText, value); }

    public Visibility ChargingVisibility { get => _chargingVisibility; private set => Set(ref _chargingVisibility, value); }

    /// <summary>The battery bar: connected devices with a known %.</summary>
    public Visibility BarVisibility { get => _barVisibility; private set => Set(ref _barVisibility, value); }

    /// <summary>"last seen X ago": disconnected devices, instead of the bar.</summary>
    public Visibility LastSeenVisibility { get => _lastSeenVisibility; private set => Set(ref _lastSeenVisibility, value); }

    public string LastSeenText { get => _lastSeenText; private set => Set(ref _lastSeenText, value); }

    public double RowOpacity { get => _rowOpacity; private set => Set(ref _rowOpacity, value); }

    public BatteryLevel Level { get => _level; private set => Set(ref _level, value); }

    public GridLength FillWidth { get => _fillWidth; private set => Set(ref _fillWidth, value); }

    public GridLength RestWidth { get => _restWidth; private set => Set(ref _restWidth, value); }

    public string AutomationName { get => _automationName; private set => Set(ref _automationName, value); }

    public void Update(DeviceState d, int threshold, DateTimeOffset now)
    {
        Name = d.DisplayName;
        Glyph = UiText.Glyph(d.Kind);
        PercentText = UiText.Percent(d.Percent);
        ChargingVisibility = d.IsCharging ? Visibility.Visible : Visibility.Collapsed;
        BarVisibility = d.IsConnected && d.Percent is not null ? Visibility.Visible : Visibility.Collapsed;
        LastSeenVisibility = d.IsConnected ? Visibility.Collapsed : Visibility.Visible;
        LastSeenText = d.IsConnected ? "" : UiText.LastSeen(d.LastSeen, now);
        RowOpacity = d.IsConnected ? 1 : DisconnectedOpacity;

        int percent = d.Percent ?? 0;
        Level = UiText.Level(percent, threshold);
        FillWidth = new GridLength(percent, GridUnitType.Star);
        RestWidth = new GridLength(100 - percent, GridUnitType.Star);
        AutomationName = UiText.AutomationName(d, now);
    }
}

/// <summary>The flyout's list (SPEC §4.2). Rows are kept and updated in place, never rebuilt.</summary>
internal sealed class FlyoutViewModel : ObservableObject
{
    private Visibility _emptyVisibility = Visibility.Collapsed;

    public ObservableCollection<DeviceRowViewModel> Rows { get; } = [];

    public Visibility EmptyVisibility { get => _emptyVisibility; private set => Set(ref _emptyVisibility, value); }

    /// <param name="visible">Visible devices in display order (the registry's order, SPEC §4.2).</param>
    public void Sync(IReadOnlyList<DeviceState> visible, int threshold, DateTimeOffset now)
    {
        var wanted = visible.Select(d => d.Id).ToHashSet(StringComparer.Ordinal);
        for (int i = Rows.Count - 1; i >= 0; i--)
            if (!wanted.Contains(Rows[i].Id)) Rows.RemoveAt(i);

        for (int i = 0; i < visible.Count; i++)
        {
            var d = visible[i];
            int at = IndexOf(d.Id, from: i);
            if (at < 0) Rows.Insert(i, new DeviceRowViewModel(d.Id));
            else if (at != i) Rows.Move(at, i);
            Rows[i].Update(d, threshold, now);
        }
        EmptyVisibility = visible.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private int IndexOf(string id, int from)
    {
        for (int i = from; i < Rows.Count; i++)
            if (Rows[i].Id == id) return i;
        return -1;
    }
}
