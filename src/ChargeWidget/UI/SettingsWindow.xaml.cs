using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using ChargeWidget.Platform;

namespace ChargeWidget.UI;

/// <summary>
/// The Settings window (SPEC §4.5). Uses WPF's built-in Windows 11 (Fluent) theme, which follows light/dark and
/// High Contrast by itself and draws the Mica backdrop (STATUS D-056). Changes apply at once; there is no Save button.
/// </summary>
public partial class SettingsWindow : Window
{
    private readonly SettingsViewModel _model;
    private readonly ThemeWatcher _theme;
    private readonly DispatcherTimer _clock;

    internal SettingsWindow(SettingsViewModel model, ThemeWatcher theme)
    {
#pragma warning disable WPF0001 // ThemeMode is marked for evaluation; it is the supported way to get the Fluent theme
        ThemeMode = ThemeMode.System;
#pragma warning restore WPF0001
        _model = model;
        _theme = theme;
        DataContext = model;
        InitializeComponent();
        ApplyTextScale();

        // Keeps "last seen X ago" current.
        _clock = new DispatcherTimer(TimeSpan.FromSeconds(30), DispatcherPriority.Background, (_, _) => _model.Refresh(), Dispatcher);
        Closed += (_, _) =>
        {
            _clock.Stop();
            _model.Dispose();
        };
    }

    internal void ApplyTextScale() => TextScale.ScaleX = TextScale.ScaleY = Math.Clamp(_theme.TextScale, 1.0, 2.25);

    /// <summary>Enter commits the name, Esc puts the stored one back.</summary>
    private void OnNameKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox box) return;
        var binding = box.GetBindingExpression(TextBox.TextProperty);
        if (e.Key == Key.Enter)
        {
            binding?.UpdateSource();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            binding?.UpdateTarget();
            e.Handled = true;
        }
    }
}
