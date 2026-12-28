# WindowFlex

Move and resize windows from inside the window, without reaching for its edges.

| Gesture | Action |
|---|---|
| Alt + right mouse button + drag | Move the window |
| Alt + left mouse button + drag | Resize from the nearest edge or corner |
| Esc during a drag | Cancel and restore the window |
| Double-click Alt + right mouse button | Maximize the window; double-click again to restore it |
| Alt + Win + Z | Undo: put the last moved, resized or maximized window back; press again to go further back |
| Alt + Win + P | Pause or resume WindowFlex |
| Shift during a drag | Move freely, without snapping or edge zones |
| Release a move at a screen edge | Left or right half; a corner gives a quarter, the top edge maximizes |

WindowFlex only acts where the point under the cursor is known to be safe, such as a title bar or empty area. An
Alt + click on a button, text field, file or web page goes to the application as usual.

## Install

**Setup:** run `WindowFlex_Setup_1.4.0_x64.exe`. Installing for the current user needs no administrator rights.

**Portable:** unzip `WindowFlex_Portable_1.4.0_x64.zip` into a writable folder and run `WindowFlex.exe`. Settings and logs
stay in that folder, because `WindowFlex.portable` sits next to the EXE. On first start the EXE also unpacks its native
libraries to `%TEMP%\.net`, so a portable run is not completely free of traces.

Neither package needs .NET installed. The packages are not code-signed, so Windows SmartScreen may warn on first run. Compare
the file against `SHA256SUMS.txt`, then choose whether to run it.

## Requirements

Windows 10 or Windows 11, x64. Microsoft's .NET 10 support list covers Windows 11 and, for Windows 10, the 1607, 1809 and
21H2 Enterprise/IoT (LTSC) editions. Windows 10 Home/Pro 22H2 is out of Microsoft's list, and whether it runs there has not been tested.

## Settings

Open the app from the tray icon. Screens: Dashboard, Hotkeys, App exceptions, Motion, Startup and tray, About. The Dashboard
lists the last 20 decisions with their reason, which shows why a gesture did or did not start in an application.

| Mode | Files |
|---|---|
| Installed | `%APPDATA%\WindowFlex\settings.json`, logs in `%LOCALAPPDATA%\WindowFlex\logs` |
| Portable | `settings.json` and `logs\` next to the EXE |

Upgrading or uninstalling never deletes your settings. To remove them, delete those folders by hand. Close WindowFlex from the tray before upgrading, because a silent upgrade stops with exit code 1 while the app is running.

## Known limits

- **Administrator windows** cannot be moved. Windows blocks this for normal programs, and WindowFlex does not work around it.
- **Maximized windows** are restored and follow the cursor, as when dragging a maximized title bar in Windows. Esc maximizes them again.
  Motion settings can make WindowFlex ignore them instead. **Fullscreen windows** are always left alone.
- **Web pages and code editors** only respond in their title rows. Inside the page, Alt + click belongs to the application,
  unless "Work anywhere in every application" is switched on under App exceptions.
- **Visual Studio Code** reports no draggable area, so its top 30 pixels are a built-in safe zone. Alt + drag there works on the
  menu and search box too. Change it under App exceptions.
- **Custom-drawn applications** may report blank areas inaccurately. If one misbehaves, set it to Disabled under App exceptions.
  See `TEST_REPORT.md` for what has and has not been tested.
- **Alt + click released very quickly:** if Alt is released within a few milliseconds of the click, the application can read it as
  an Alt tap and open its menu.

## Build

Requires the .NET 10 SDK and Inno Setup 6.

```bash
powershell -ExecutionPolicy Bypass -File build.ps1
```

Packages land in `dist\`. To sign, pass `-CertThumbprint <thumbprint> -TimestampUrl <url>`; `signtool` must be on PATH.

Tests that use real input move the real cursor and only run when asked. Do not use the mouse while they run, and exit any running WindowFlex first: its hook would take the test input, so these tests skip themselves while one runs.

```bash
powershell -Command "$env:WINDOWFLEX_DESKTOP_TESTS='1'; dotnet test tests/WindowFlex.Tests --filter Category=Desktop"
```

Design decisions are in `docs/ARCHITECTURE.md`.

## License

[MIT](LICENSE)
