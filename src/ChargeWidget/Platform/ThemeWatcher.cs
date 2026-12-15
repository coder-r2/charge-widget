using System.Windows;
using Microsoft.Win32;
using Windows.UI.ViewManagement;

namespace ChargeWidget.Platform;

/// <summary>
/// Windows appearance settings the UI follows live (SPEC §4.3): app mode (light/dark), High Contrast and text size.
/// The taskbar's own mode (for the tray glyph) is a separate Windows setting.
/// </summary>
internal sealed class ThemeWatcher : IDisposable
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    // Must stay referenced: its events stop when it is collected.
    private readonly UISettings _settings = new();

    public ThemeWatcher()
    {
        _settings.ColorValuesChanged += OnChanged;
        _settings.TextScaleFactorChanged += OnChanged;
        SystemParameters.StaticPropertyChanged += OnSystemParameterChanged;
    }

    /// <summary>Raised on any thread when a setting that affects the UI changed.</summary>
    public event Action? Changed;

    /// <summary>App mode is dark: the documented test is a dark system background colour.</summary>
    public bool IsDark
    {
        get
        {
            var c = _settings.GetColorValue(UIColorType.Background);
            return c.R + c.G + c.B < 3 * 128;
        }
    }

    /// <summary>Windows "Text size" (Accessibility), 1.0–2.25.</summary>
    public double TextScale => _settings.TextScaleFactor;

    public static bool IsHighContrast => SystemParameters.HighContrast;

    /// <summary>The taskbar is light (Windows mode = light). No public API exists; absent means dark.</summary>
    public static bool IsTaskbarLight()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
            return key?.GetValue("SystemUsesLightTheme") is int v && v != 0;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private void OnChanged(UISettings sender, object args) => Changed?.Invoke();

    private void OnSystemParameterChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.HighContrast)) Changed?.Invoke();
    }

    public void Dispose()
    {
        _settings.ColorValuesChanged -= OnChanged;
        _settings.TextScaleFactorChanged -= OnChanged;
        SystemParameters.StaticPropertyChanged -= OnSystemParameterChanged;
    }
}
