# Changelog

## 1.4.0

- Undo: Alt + Win + Z puts the last window moved, resized or maximized with WindowFlex back where it was. Pressing it again goes
  further back, up to 20 steps. Cancelled gestures and plain clicks do not use up a step.
- Pause: Alt + Win + P pauses and resumes WindowFlex from any application, with a tray notification. While paused, the undo
  shortcut is released too.
- Both shortcuts can be changed or switched off under Hotkeys, which also says when another program already owns one.

## 1.3.0

- Double-click the move gesture (Alt + right mouse button by default) to maximize the window under the cursor, and again to
  restore it. It follows the assigned move button and can be switched off under Hotkeys.
- A plain click on a maximized window no longer restores it: the window is restored only once the press turns into a drag.
  Edge zones likewise apply only after a real drag.

## 1.2.1

- The Dashboard cheat sheet now explains snapping: snap to edges (Shift to move freely), half screen, quarter screen and maximize.
  Each line shows only while its feature is switched on.

## 1.2.0

- Snapping: while moving or resizing, window edges snap to screen edges and to the edges of other windows. Hold Shift to move freely.
- Edge zones: release a move at the left or right screen edge for half the screen, at a corner for a quarter, at the top edge to maximize.
  A translucent preview shows where the window will go.
- Visual feedback: the cursor shows the move or resize arrow during a gesture, and a label next to it shows the window size while resizing.
- All of these can be switched off under Motion.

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
