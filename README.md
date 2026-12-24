<div align="center">

<img src="assets/icon.png" width="72" alt="Navy Night icon">

# Navy Night for Windows

**Turns the whole Windows 11 screen a soft navy, like a code editor at night.**

Windows 11 · C# / .NET Framework 4.8 · one 70 KB `.exe` · no admin rights · no internet

[Get started](#get-started) · [Features](#features) · [Limits](#limits) · [How it works](#how-it-works) · [Roman Urdu guide](README.roman-urdu.md)

</div>

![A sample app in Windows dark mode, and the same app with Navy Night](assets/before-after.png)

<sub>A made-up sample app, with the right side recoloured by the app's own colour code.</sub>

Windows dark mode is black with bright white text. Navy Night softens both, in every app at once: black becomes `#282C34`, white becomes `#ABB2BF`, and red, green and blue stay recognisable.

## Features

- **Four colours:** Editor navy, Midnight navy, Slate grey and Soft black.
- **Sliders** for strength, text brightness, dimming and warmth. Warmth does not turn the navy grey.
- **A mode for each app,** so videos keep their true colours and apps that are already navy are left alone.
- **Evening mode** dims and warms the screen between the hours you choose.
- **Tray icon and shortcut** to switch it on or off. The shortcut can be changed.
- **Emergency shortcut** that brings normal colours back even if the app freezes.
- **Private:** no account, tracking or network use.

![The three pages of the settings window: Colours, Apps, Evening and shortcuts](assets/screenshot.png)

## Get started

1. In Windows, open **Settings > Personalization > Colors** and choose **Dark**. In light mode, white windows turn grey instead of navy.
2. Build the app from this folder. Nothing needs to be installed, because the compiler is already part of Windows.

   ```powershell
   powershell -ExecutionPolicy Bypass -File build.ps1
   ```

3. Run `dist\NavyNight.exe`. A moon icon appears near the clock.

For a matching accent colour, use `#26324E` on the same Windows Colors page.

| Action | How |
| --- | --- |
| On or off | Click the moon, or `Ctrl+Alt+Shift+N` |
| Colour and app menu | Right-click the moon |
| Normal colours at once | `Ctrl+Alt+Shift+R` |
| Start with Windows | Settings > **Evening and shortcuts** (off by default) |

### App modes

| Mode | Use it for |
| --- | --- |
| **Navy** | Apps in dark mode. This is the default |
| **Dim + warm** | Apps that are already navy, such as VS Code |
| **Invert** | Apps that only have a light mode |
| **Off** | Photos and video |

### Remove it

Choose **Settings > Evening and shortcuts > Remove from this PC**, then delete the `.exe`. This clears the settings folder (`%APPDATA%\NavyNight`) and the startup entry, the only registry value the app writes.

## Limits

- **One effect for the whole screen.** The app in front decides the mode, so windows beside it change too.
- **Nothing can be darker than the navy.** A dark grey such as `#202020` becomes `#383D45`.
- **A browser counts as one app,** so a video in a tab cannot have its own mode.
- **Screenshots vary.** `Win+PrtScn` and desktop duplication capture the changed colours. Windows Graphics Capture records the true ones.
- **Other colour tools can clash.** If one already controls the screen colours, Navy Night says so and takes over after it closes. Night light adds to the app's own warmth, so use only one.

## How it works

Navy Night gives Windows a 5x5 colour matrix through the Magnification API (`MagSetFullscreenColorEffect`). Windows applies it to the whole screen, so no window is drawn on top.

- **No polling for apps:** Windows events report when another app comes to the front.
- **Smooth changes:** a 250 ms fade between modes.
- **Safe to crash:** Windows drops the matrix when the process ends, and the emergency shortcut runs on its own thread.

It uses .NET Framework because Windows 11 already includes it, which keeps the app to one small file.

| File | Job |
| --- | --- |
| `src/ColorMath.cs` | Colour matrix for each mode |
| `src/ScreenEffect.cs` | Applies and fades the matrix |
| `src/ForegroundWatcher.cs` | Notices which app is in front |
| `src/TrayApp.cs` | Connects settings, clock, tray and effect |
| `src/Hotkeys.cs` | On/off and emergency shortcuts |
| `src/Conflicts.cs` | Detects Magnifier, Color filters, Night light and HDR |
| `src/Settings.cs`, `src/StartupOption.cs` | Settings file and startup entry |
| `src/SettingsForm.cs`, `src/Controls.cs`, `src/Theme.cs` | Settings window |

## Tests

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1 -Test
```

This runs 84 unit checks and 38 screen checks that read real pixels. It takes about 2 minutes. Exit Navy Night first, and leave the mouse and keyboard alone while it runs.

All of them passed on Windows 11 Pro 25H2 with one 1920x1080 screen. When idle, the app used 31 ms of CPU time in 47 seconds and 25 MB of memory.

**Not tested:** two monitors, HDR, display scaling above 100%, sleep and resume, and starting after a real reboot.
