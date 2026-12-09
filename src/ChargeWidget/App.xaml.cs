using System.Windows;

namespace ChargeWidget;

/// <summary>
/// Application entry. The app has no main window (SPEC §4): the UI is a tray icon plus
/// an on-demand flyout. Until the tray icon exists (PLAN P5.2) the process simply stays
/// alive headless, which is what the Phase 0 size/memory baseline measures.
/// </summary>
public partial class App : Application
{
}
