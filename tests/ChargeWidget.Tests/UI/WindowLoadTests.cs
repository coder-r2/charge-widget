using System.Runtime.ExceptionServices;
using System.Windows;
using ChargeWidget.Core;
using ChargeWidget.Platform;
using ChargeWidget.Settings;
using ChargeWidget.Tests.Core;
using ChargeWidget.UI;

namespace ChargeWidget.Tests.UI;

/// <summary>
/// Loads the real XAML of each window (on an STA thread, never shown), so markup errors fail here instead of
/// in the tray app, where they are only logged. Added after the Settings window failed to open (2026-12-29).
/// </summary>
public sealed class WindowLoadTests : IDisposable
{
    private readonly TempDir _dir = new();

    public void Dispose() => _dir.Dispose();

    private static void OnSta(Action action)
    {
        ExceptionDispatchInfo? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                if (Application.ResourceAssembly is null) Application.ResourceAssembly = typeof(App).Assembly;
            }
            catch (InvalidOperationException)
            {
                // Already set by another test.
            }
            try
            {
                action();
            }
            catch (Exception ex)
            {
                error = ExceptionDispatchInfo.Capture(ex);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        error?.Throw();
    }

    [Fact]
    public void SettingsWindow_Loads() => OnSta(() =>
    {
        var settings = new SettingsStore(_dir.File("settings.json"));
        using var registry = new DeviceRegistry(new DeviceCache(), settings);
        registry.Apply("p", [Make.Reading("bt:1", 92, name: "Epic M1")]);
        using var theme = new ThemeWatcher();
        var model = new SettingsViewModel(registry, settings, registry.Forget, new StartupManager(@"C:\nowhere\x.exe"), a => a());
        var window = new SettingsWindow(model, theme);
        window.Close();
    });

    [Fact]
    public void FlyoutWindow_Loads() => OnSta(() =>
    {
        using var theme = new ThemeWatcher();
        var model = new FlyoutViewModel();
        model.Sync([new DeviceState("a", "Epic M1", "Epic M1", DeviceKind.Mouse, true, 92, false, DateTimeOffset.Now, false)], 20, DateTimeOffset.Now);
        var window = new FlyoutWindow(model, () => { }, () => new PixelRect(0, 0, 1, 1), theme);
        window.Close();
    });
}
