# Charge Widget

A tiny battery indicator for the Windows taskbar. It lives in the notification area (next to the clock), and when you click it you get a little popup showing the battery level of your wireless stuff.

I built this because I got tired of opening Bluetooth settings to check my mouse, and opening NGENUITY just to see how much charge my headset has left. Now it's one click.

> **Heads up: this is a personal project.** I made it for my own setup (one Bluetooth mouse and a HyperX Cloud Stinger 2 Wireless headset on Windows 11). It works well for me, but I haven't tested it on other machines or devices. If you clone it, it might not build or behave the way you expect. You're welcome to try it, but expect some rough edges.

## What it does

- **Battery icon in the tray.** Hover over it to see every device and its percentage in the tooltip.
- **Click for a popup** with a row per device: an icon, the name, the percentage, and a battery bar. A ⚡ shows up while a device is charging.
- **Disconnected devices stay listed, greyed out**, with the last known percentage and when it was last seen, so you can still tell how much charge your headset had before you switched it off.
- **Low battery alerts.** You get one Windows notification when a device drops below a threshold you pick (20% by default). It won't nag you again until the device has been charged.
- **Rename or hide devices** in Settings, for example to call "Epic M1" just "Mouse".
- **Follows your Windows theme**, light or dark, and switches when you change it.
- **Start with Windows**, if you want it. It's off by default.

That's all it does. There's no window in the taskbar, no account, no telemetry, and nothing goes over the network.

## Supported devices

- **Bluetooth devices that report their battery to Windows.** If Windows shows a percentage for the device under Settings → Bluetooth & devices, Charge Widget will show it too. That covers most Bluetooth LE mice, keyboards and earbuds. Some older devices don't report a battery at all, and those are simply not listed.
- **HyperX Cloud Stinger 2 Wireless**, read directly from its USB dongle. NGENUITY doesn't need to be running. It only uses the two read-only requests that NGENUITY itself uses for battery and charging status, so it doesn't touch the headset's settings. Other HyperX headsets aren't supported.

## Getting it

1. Download `ChargeWidget.exe` from the [latest release](../../releases/latest).
2. Put it wherever you like, for example `%LOCALAPPDATA%\Programs\ChargeWidget\`.
3. Double-click it.

That's it. There's no installer, no admin rights and no .NET to install, because it's all in the one exe. Windows SmartScreen may warn you the first time because the exe isn't signed. Click **More info → Run anyway**.

**Can't see the icon?** Windows 11 puts new tray icons in the hidden area. Click the **^** next to the clock to find it. To keep it visible, go to **Settings → Personalization → Taskbar → Other system tray icons** and turn on Charge Widget.

### Using it

- **Left-click** the icon to open the popup. Click anywhere else or press Esc to close it. The ⟳ button refreshes right away. Otherwise it checks every minute and also whenever a device connects or disconnects.
- **Right-click** for the menu: Refresh now, Settings…, Start with Windows, Exit.
- **Settings** lets you rename, hide or forget devices, set the alert threshold (5–50%), and turn notifications or Start with Windows on and off.

If you move the exe, just run it once from its new location and Start with Windows will update itself.

### Removing it

Turn off Start with Windows, choose Exit, and delete the exe. Your settings are kept in `%APPDATA%\ChargeWidget\`; delete that folder too if you want everything gone.

## Things to know

- **Some Bluetooth headsets only report battery in 10% steps.** That's a limitation of the Bluetooth hands-free profile, not this app.
- **Bluetooth devices only show a fresh reading while connected.** When a device disconnects, you'll see its last known value, greyed out.
- **The headset part relies on a reverse-engineered protocol.** HyperX could change it in a firmware update. If that happens, the headset row will just go grey; nothing breaks.
- **The ⚡ charging indicator on the headset hasn't been fully verified**, because I didn't have the charging cable handy while building this.
- **The exe is big (about 65 MB)** because it bundles the .NET runtime so you don't have to install anything.

## Troubleshooting

Something not showing up? Run it with logging turned up:

```
ChargeWidget.exe --verbose
```

Then look at `%APPDATA%\ChargeWidget\logs\chargewidget.log`. It records which devices were found, what each one reported, and any errors.

## Building it yourself

You'll need Windows 10/11 and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
./build.ps1 build     # debug build
./build.ps1 test      # unit tests
./build.ps1 publish   # single-file exe in artifacts/
```

There's also a small command-line tool in `tools/probe` that I used to poke at the devices while figuring things out (`probe bt`, `probe hyperx`, `probe monitor`).

If you're curious how it was put together, the design docs are in the repo:

- [`SPEC.md`](SPEC.md): what the app is supposed to do.
- [`PLAN.md`](PLAN.md): how the work was split up.
- [`STATUS.md`](STATUS.md): progress and every decision made along the way.
- [`docs/stinger2-protocol.md`](docs/stinger2-protocol.md): the headset's USB protocol, as far as I could work it out.

Built with C#, .NET 10 and WPF.
Driven with Claude Code
