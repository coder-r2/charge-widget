using Microsoft.Win32;

namespace ChargeWidget.Platform;

/// <summary>Calls back when Windows resumes from sleep (SPEC §7.4).</summary>
internal sealed class ResumeNotifier : IDisposable
{
    private readonly Action _onResume;

    public ResumeNotifier(Action onResume)
    {
        _onResume = onResume;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume) _onResume();
    }

    public void Dispose() => SystemEvents.PowerModeChanged -= OnPowerModeChanged;
}
