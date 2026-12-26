# Changelog

## 1.1.0

- "Work anywhere in every application" switch: every application behaves as Anywhere, except profiles set to Disabled.
- Maximized windows are restored and follow the cursor by default, as when dragging a maximized title bar in Windows. Esc maximizes them again.
  This makes WindowFlex work in maximized browsers such as Brave.
- Settings saved by 1.0.0 with the maximized behaviour at its old default (Ignore) are moved to the new default once. Other settings are kept.
- Fixed: a restored window did not land under the cursor, and a release during the restore left it at its old position.
- Tests that use real input skip themselves while another WindowFlex is running.

## 1.0.0

First release.

- Alt + left drag resizes, Alt + right drag moves a window. Modifier and buttons are configurable.
- Safe-area detection: a gesture starts only where the point is proven safe. Clicks on controls are given back to the application.
- Per-application profiles with Disabled, Safe zones and Anywhere modes, plus user-defined safe bands.
- Tray icon, start at sign-in, English and Turkish interface, JSON settings, log files.
- Setup and portable packages, both self-contained for Windows x64.
