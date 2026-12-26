# WindowFlex Architecture

Binding design for every contributor. Contracts live in `src/WindowFlex.Core/Contracts.cs` and
`AppSettings.cs`. Do not change them without the lead engineer's agreement.

## Priorities

1. Windows compatibility. 2. Never break mouse and keyboard. 3. Low resource use. 4. UX. 5. Easy distribution.

## Modules

| Project | Depends on | Owns |
|---|---|---|
| WindowFlex.Core | - | Contracts, settings model, pure geometry and decision logic |
| WindowFlex.Settings | Core | JSON store, portable detection, HKCU Run auto-start, file logger |
| WindowFlex.InputManager | Core | WH_MOUSE_LL thread, hook state machine, SendInput replay |
| WindowFlex.WindowEngine | Core, InputManager | Target resolution, hit testing, UIA, SetWindowPos loop, `IWindowFlexEngine` |
| WindowFlex.UI | Core, Settings, WindowEngine | WPF MVVM shell, tray, localisation. Assembly name `WindowFlex` |
| WindowFlex.Tests | all but UI | xUnit |
| installer/ | - | Inno Setup script |

The UI creates the engine only with `WindowFlex.WindowEngine.EngineFactory.Create(IAppLog log, AppSettings settings)`
and uses only `IWindowFlexEngine`.

## Input design (the critical part)

The hook callback must never block: Windows silently drops slow low-level hooks, and a slow hook lags
the cursor for the whole system. **No UIA, no SendMessage, no logging I/O, no allocation-heavy work in
the callback.**

* The hook runs on a dedicated AboveNormal thread with its own message loop.
* Only `GetAsyncKeyState` for modifiers and non-blocking state changes happen in the callback. Held mouse buttons are
  tracked from the hook's own events, never from async key state.
* `SendInput` never runs on the hook thread. An injected event comes back to the same hook, and Windows silently removes
  a hook that cannot answer in time. A dedicated injector thread sends replays and the menu mask; real button events that
  arrive during a replay are held and sent after it, so order is preserved.
* Events carrying our `dwExtraInfo` signature pass untouched. Other injected events are treated as normal
  input, so other tools and our own tests still work.

### Deferred decision state machine

`HookStateMachine` is pure (no Win32) and unit tested. States:

* **Idle.** Button down + exact modifier match + no other mouse button held + engine enabled → enter **Pending**,
  swallow, queue a decision request (point, button, time). Anything else passes.
* **Pending.** Buffer every button event in order and swallow it. Swallow moves too, so a replayed click lands
  on the original point. Decision thread answers:
  * **Accept** → **Active**. Buffered up event for that button means the gesture is already over: end it.
  * **Reject** → **Idle**, replay the buffered buttons in order through SendInput with our signature, no move
    flag. Alt+click, Alt+double-click and context menus therefore still reach the application.
  * Failsafe: if a Pending state is older than 300 ms when any event arrives, force Reject.
* **Active.** Moves pass (cursor must move) and publish the latest point to the worker without queueing (coalesced).
  Gesture button up: swallow, end. Any other button down: swallow, cancel the gesture and restore the original rect.
  Esc is polled by `GetAsyncKeyState` in the worker tick, and also cancels.

### Do not rely on GetAsyncKeyState for the gesture button

A swallowed button never updates async key state. Failsafes instead: the worker tick cancels when the target window
is gone, on session lock (`WTS` notification or `SystemEvents.SessionSwitch`), and when `OpenInputDesktop` shows
that the input desktop is no longer accessible (UAC secure desktop). A new button down while Active ends the old
gesture first. On disable or dispose, an in-progress gesture is cancelled and buffered events are replayed.

### Modifier side effects

Releasing Alt or Win after a swallowed click opens the app menu or Start. When a gesture becomes Active and the
modifier includes Alt or Win, inject the unassigned key `VK 0xE8` down and up with our signature, once.

### Hook health

Reinstall the hook after resume from sleep and every 5 minutes when Idle (`Unhook` then `SetWindowsHookEx` on the
hook thread). If `SetWindowsHookEx` fails, `State` becomes `Faulted`, log it, and retry every 5 s.

## Decision pipeline

Runs on a dedicated decision thread, with a hard budget of `NcHitTestTimeoutMs + UiaTimeoutMs`. **Unknown means refuse.**

1. Target: `WindowFromPoint`, then `GetAncestor(GA_ROOT)`. Refuse when invisible, cloaked (`DWMWA_CLOAKED`), minimized,
   `WS_CHILD`, belonging to our process, or class is one of `Progman`, `WorkerW`, `Shell_TrayWnd`,
   `Shell_SecondaryTrayWnd`, `NotifyIconOverflowWindow`, `TopLevelWindowForOverflowXamlIsland`,
   `Windows.UI.Core.CoreWindow`, `XamlExplorerHostIslandWindow`, `MultitaskingViewFrame`, `TaskSwitcherWnd`, `#32768`,
   `tooltips_class32`, `ForegroundStaging`.
2. Profile by lower-cased process name (`QueryFullProcessImageName` with `PROCESS_QUERY_LIMITED_INFORMATION`). If it can
   not be opened (likely elevated), refuse. `Disabled` refuses.
3. State: fullscreen (rect covers monitor and no `WS_CAPTION`) always refuses. Maximized: `Ignore` refuses;
   `RestoreAndContinue` restores on Active and re-anchors the window under the cursor proportionally.
   Resize also requires `WS_THICKFRAME`. Move refuses `WS_POPUP` windows without `WS_CAPTION` unless Anywhere.
4. `Anywhere` accepts here.
5. User zones: a point inside `AppProfile.SafeZones` (scaled by the window's DPI) accepts.
6. `SendMessageTimeout(WM_NCHITTEST, SMTO_ABORTIFHUNG | SMTO_BLOCK, NcHitTestTimeoutMs)`.
   `HTCAPTION` or a sizing border accepts. Custom title bars in Chromium and Electron answer `HTCAPTION` on their drag
   regions, so this is how Chrome, Edge and VS Code are supported. `HTCLOSE`, `HTMINBUTTON`, `HTMAXBUTTON`, `HTSYSMENU`,
   `HTMENU`, `HTHELP`, `HTVSCROLL`, `HTHSCROLL` refuse. A timeout refuses. `HTCLIENT` continues, first asking the child
   window at the point the same question, because Explorer's title bar is a child that alone answers `HTCAPTION`.
7. Child-window class guard using `RealChildWindowFromPoint` from the root: `Chrome_RenderWidgetHostHWND` (web content)
   refuses, with no UIA call.
8. UIA `AutomationElement.FromPoint` on a dedicated MTA thread, waited with `UiaTimeoutMs`. Timeout or exception refuses,
   and a stuck UIA thread is abandoned and replaced. Classification in pure `ControlTypeClassifier`:
   * Refuse: Button, CheckBox, ComboBox, DataGrid, DataItem, Document, Edit, Header, HeaderItem, Hyperlink, Image, List
     (unless `AllowBlankListArea` and the element itself is the List), ListItem, Menu, MenuBar, MenuItem, ProgressBar,
     RadioButton, ScrollBar, Slider, Spinner, SplitButton, Tab, TabItem, Table, Text, Thumb, Tree (unless blank-area rule),
     TreeItem, Calendar, ToolTip, unknown.
   * Accept: Window when `IsInvokePatternAvailable` is false. Pane, TitleBar, ToolBar, StatusBar, Group, Separator, Custom
     only when `IsKeyboardFocusable` and `IsInvokePatternAvailable` are both false. A focusable Pane is treated as a
     custom-drawn surface and refused.
   * Chromium hosts (`Chrome_WidgetWin*`) answering `HTCLIENT` are refused before UIA, since a UIA query switches the
     browser's accessibility mode on.

## Motion

* Snapping (1.2.0) works on visible frames (`DWMWA_EXTENDED_FRAME_BOUNDS`), converted to window rects with per-gesture insets, so
  windows meet edge to edge without the invisible resize borders. Targets are work-area edges and, optionally, the visible frames
  of other top-level windows collected once at gesture start. Pure logic is in `SnapMath`. Shift held bypasses snapping and zones;
  a click without movement never snaps. Edge zones count only where the cursor stops (an edge not shared with another monitor).
* Feedback: the zone preview and size label are click-through, never-activated layered windows on their own thread
  (`GestureOverlay`, one static window procedure routed per window). The move or resize arrow is shown by swapping the system
  cursors with `SetSystemCursor` for the gesture and reloading the user scheme with `SPI_SETCURSORS` at the end and at engine start.

* A single worker thread owns the gesture. It waits on an event; per tick it reads the latest point, runs pure math, then
  calls `SetWindowPos` with `SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER | SWP_ASYNCWINDOWPOS`. ASYNC keeps a hung
  target from hanging us. Rate is capped by `UpdateRateHz`. When idle the thread blocks: **0% CPU**.
* `BringToFront`: best effort once on Active.
* Coordinates: physical pixels everywhere. The process is PerMonitorV2. Mouse delta is absolute from gesture start
  (`current - start`, scaled by `Sensitivity`) so rounding never accumulates.
* DPI crossing: a window crossing monitors may change size through `WM_DPICHANGED`. Move anchors at top-left and only uses
  `SWP_NOSIZE`, so we never fight it.
* Resize handle: the window splits into a 3x3 grid. Corners give corner handles, edge cells give that edge. Centre cell:
  nearest edge, or symmetric resize when `CenterCellResizesSymmetrically`.
* Minimum size: `max(MinWidthDip * dpi/96, GetSystemMetrics(SM_CXMINTRACK))`. Read the rect back on later ticks. If the
  window refused to shrink, remember that as a learned minimum and keep the opposite edge anchored (left/top drags must
  not make the window slide).
* Move clamp keeps `MinVisibleDip` of the window on the union of work areas. Resize clamp stops dragged edges at the work
  area of the monitor under the cursor.
* Monitors are re-read at gesture start, so changes need no notifications.

## Pure logic required in Core (unit tested)

`GestureMath`: `ResizeHandle HandleFromPoint(RectI, PointI, bool symmetricCentre, out bool symmetric)`,
`RectI ApplyResize(RectI start, ResizeHandle, bool symmetric, int dx, int dy, int minW, int minH, RectI? clamp)`,
`RectI ApplyMove(RectI start, int dx, int dy, IReadOnlyList<RectI> workAreas, int minVisiblePx)`.
`SafeZoneEvaluator.Contains(RectI window, PointI p, IEnumerable<SafeZone>, double dpiScale)`.
`ProfileResolver.Resolve(AppSettings, string processName)`.
`ControlTypeClassifier.Classify(string programmaticTypeName, bool isKeyboardFocusable, bool hasInvokePattern, AppProfile)`.

## Settings and paths

* Installed: `%APPDATA%\WindowFlex\settings.json`, logs in `%LOCALAPPDATA%\WindowFlex\logs`.
* Portable: an empty file `WindowFlex.portable` next to the EXE puts settings in `<exe>\settings.json` and logs in `<exe>\logs`.
* Portable + read-only folder: fall back to the installed paths and log it.
* Uninstall and upgrade never delete user settings.
* Undo and pause shortcuts use `RegisterHotKey` on a message-only window, not a keyboard hook. Undo entries (window, process id,
  rectangle, `WINDOWPLACEMENT`) belong to the motion thread, which records them when a gesture ends.
* Auto-start: `HKCU\...\Run` value `WindowFlex` = `"<exe>" --tray`.

## Process model and security

* `asInvoker`; no admin. UIPI means elevated windows can't be controlled: this is documented, never worked around.
* No uiAccess, no code injection (no global DLL hooks), no network calls.
* Single instance: named mutex `Local\WindowFlex.SingleInstance`. A second launch signals named event
  `Local\WindowFlex.ShowWindow` and exits.
* The main window is destroyed when hidden, so the tray state stays small. Tray uses WinForms `NotifyIcon`, which
  re-registers on `TaskbarCreated` after an Explorer restart.
