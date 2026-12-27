# hue-lights

A Windows desktop app with XAML.

Started with WPF (C# · .NET).

Shows your Philips Hue lights per room: every light is a bar that you drag to dim, with a button to switch it. Switch a whole room, put rooms in your own order (drag the
heading, or use the arrow button and the arrow keys) and hide rooms (the settings bring them back). The list updates itself when something changes elsewhere. The
interface is English and Dutch, and follows the light or dark theme of Windows unless you pick one in the settings. It does the same as the `hue-lights-plugin`
browser extension, without its demo mode.

On first start the settings open: click **Search**, then **Pair**, and press the round button on the bridge within 30 seconds.

## Layout

- `src/hue-lights.Core`: the Hue API, settings, texts and view models. No WPF, so the tests also run on Linux.
- `src/hue-lights`: the WPF window.

## Data

The address of the bridge, the application key and your preferences are stored unencrypted in
`%LOCALAPPDATA%\hue-lights\settings.json`. Searching for a bridge uses `https://discovery.meethue.com`; everything else stays on
your network. The bridge has a certificate that Windows does not trust, so the app remembers it when pairing and accepts only that
one afterwards. If it changes, pair again.

## Build

```sh
dotnet build -p:EnableWindowsTargeting=true
```

## Test

```sh
dotnet test -p:EnableWindowsTargeting=true
```

## Installer

```powershell
powershell -ExecutionPolicy Bypass -File installer\build.ps1
```

This needs [Inno Setup 6](https://jrsoftware.org/isinfo.php) (6.3 or later) and writes `out\hue-lights-setup-<version>.exe`. The version comes from
`src/hue-lights/hue-lights.csproj`. The installer is for 64-bit Windows, contains .NET, and installs for the current user without
administrator rights.

It is not signed, so SmartScreen can warn when someone downloads it: choose **More info**, then **Run anyway**.

Uninstalling keeps `%LOCALAPPDATA%\hue-lights`, with the application key of the bridge in it. Delete that folder yourself if you do
not want to keep it.
