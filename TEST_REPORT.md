# WindowFlex Test Report (1.0.0 to 1.4.0)

Date: 2026-11-02. Machine: Windows 11 Pro 10.0.26300 x64, one monitor at 2560x1440, 96 DPI (100%), .NET SDK 10.0.403.

**Summary.** WindowFlex works on this one machine, in the applications listed below. Input in these tests was injected with
`SendInput`, not produced by a physical mouse. Multi-monitor, scaled DPI, Windows 10, a clean PC and TIA Portal were **not tested**.

## Results

| Test | Result |
|---|---|
| Unit tests (geometry, state machine, classifier, settings, auto-start) | 264 of 264 passed |
| Desktop tests with real input on an owned window | 8 of 8 passed, in each of 5 consecutive runs |
| Real-application test | Completed; results in the table below |
| Setup: install for current user, shortcuts, auto-start value | Passed, on the final binary |
| Setup: upgrade keeps settings | Passed, on the final binary |
| Setup: uninstall removes files, shortcuts and registry values, keeps settings | Passed, on the final binary |
| Setup: silent upgrade while the app runs | Refused with exit code 1; the app stayed running |
| Portable: runs from the ZIP, settings next to the EXE, nothing in `%APPDATA%` or the registry (log file location not observed: no log line was written) | Passed, on the final binary |
| Settings persist across restart | Passed |
| Single instance: a second launch opens the first window and exits | Passed |
| Close to tray keeps the process alive | Passed |
| Turkish and English strings | 141 keys in each, same keys, none missing |
| Interface | Screenshots checked in dark Turkish, dark English, light Turkish |
| Packages signed | No. Both report `NotSigned` |

## Resource use

Measured on the final portable package, with `--tray` start and no gestures.

| State | Working set | Private memory |
|---|---|---|
| Tray start, after 10 s | 83 MB | 26 MB |
| Tray start, after 40 s | 83 MB | 25 MB |
| Window open | 158 MB | 107 MB |
| After closing the window to the tray | 20 MB | 101 MB |

- Idle CPU over 30 s: 0.0 ms, 0.000% of one core.
- Opening the window once leaves about 100 MB of private memory committed, even though the working set drops to 20 MB.
- CPU and latency during a drag were **not measured**.
- Package sizes: Setup 49.5 MB, Portable ZIP 66.7 MB (the EXE is uncompressed inside it).

## Real applications

Fresh windows opened by the test only, default settings. Decision time is from button press until the decision. The hook passes
other input on immediately, except that a click is held until its decision is made.

| Application | Point | Gesture | Decision | Reason | Decision ms | Window changed |
|---|---|---|---|---|---|---|
| File Explorer | Title bar blank | Move | accepted | Non-client drag region (child window) | 10 | yes |
| File Explorer | Title bar blank | Resize | accepted | Non-client drag region (child window) | 7 | yes |
| File Explorer | Content centre | Resize | accepted | UI Automation safe region | 6 | yes |
| File Explorer | File item | Resize | refused, click replayed | UI Automation refused or timed out | 7 | no |
| Notepad | Title bar blank | Move | accepted | Non-client drag region | 5 | yes |
| Notepad | Title bar blank | Resize | accepted | Non-client drag region | 7 | yes |
| Notepad | Content centre | Resize | refused, click replayed | UI Automation refused or timed out | 8 | no |
| Microsoft Edge | Title bar blank | Move | accepted | Non-client drag region | 6 | yes |
| Microsoft Edge | Title bar blank | Resize | accepted | Non-client drag region | 1 | yes |
| Microsoft Edge | Content centre | Resize | refused, click replayed | Window is not resizable | 6 | no |
| Google Chrome | Title bar blank | Move | accepted | Non-client drag region | 5 | yes |
| Google Chrome | Title bar blank | Resize | accepted | Non-client drag region | 2 | yes |
| Google Chrome | Content centre | Resize | refused, click replayed | Web content | 7 | no |
| Visual Studio Code | Title bar blank | Move | accepted | User safe zone | 3 | yes |
| Visual Studio Code | Title bar blank | Resize | accepted | User safe zone | 7 | yes |
| Visual Studio Code | Content centre | Resize | refused, click replayed | Web content | 2 | no |
| Microsoft Word | Title bar blank | Move | accepted | Non-client drag region | 5 | yes |
| Microsoft Word | Title bar blank | Resize | accepted | Non-client drag region | 3 | yes |
| Microsoft Word | Content centre | Resize | refused, click replayed | UI Automation refused or timed out | 25 | no |
| Microsoft Excel | Title bar blank | Move | accepted | Non-client drag region | 3 | yes |
| Microsoft Excel | Title bar blank | Resize | accepted | Non-client drag region | 3 | yes |
| Microsoft Excel | Content centre | Resize | refused, click replayed | UI Automation refused or timed out | 23 | no |

Reading the table:

- **Microsoft Edge, content centre:** a first-run bubble of the throwaway profile covered the point, so this row tested that bubble,
  not the web page. The same check on web content is the Chrome row.
- **Visual Studio Code:** its title row reports no drag region, so only the built-in safe zone (top 30 pixels) enables it. That zone also
  covers the menu and search box while Alt is held.
- **File Explorer, content centre:** accepted on purpose. This is the blank list area, enabled by the built-in Explorer profile.
- **Excel:** the content row used a real worksheet. On Excel's empty workspace with no workbook open, the same gesture was accepted.
- Refusals show one combined reason for UI Automation, so a refusal and a timeout cannot be told apart. All decisions took 30 ms or less.

### With "Work anywhere in every application" switched on

Tested on 2026-11-07 with the same test windows and points as above.

| Application | Point | Gesture | Decision | Reason | Decision ms | Window changed |
|---|---|---|---|---|---|---|
| File Explorer | Title bar blank | Move | accepted | Anywhere profile | 11 | yes |
| File Explorer | Title bar blank | Resize | accepted | Anywhere profile | 7 | yes |
| File Explorer | Content centre | Resize | accepted | Anywhere profile | 6 | yes |
| File Explorer | File item | Resize | accepted | Anywhere profile | 5 | yes |
| Notepad | Title bar blank | Move | accepted | Anywhere profile | 7 | yes |
| Notepad | Title bar blank | Resize | accepted | Anywhere profile | 5 | yes |
| Notepad | Content centre | Resize | accepted | Anywhere profile | 7 | yes |
| Microsoft Edge | Title bar blank | Move | accepted | Anywhere profile | 7 | yes |
| Microsoft Edge | Title bar blank | Resize | accepted | Anywhere profile | 7 | yes |
| Microsoft Edge | Content centre | Resize | refused, click replayed | Window is not resizable | 4 | no |
| Google Chrome | Title bar blank | Move | accepted | Anywhere profile | 7 | yes |
| Google Chrome | Title bar blank | Resize | accepted | Anywhere profile | 7 | yes |
| Google Chrome | Content centre | Resize | accepted | Anywhere profile | 7 | yes |
| Visual Studio Code | Title bar blank | Move | accepted | Anywhere profile | 6 | yes |
| Visual Studio Code | Title bar blank | Resize | accepted | Anywhere profile | 7 | yes |
| Visual Studio Code | Content centre | Resize | accepted | Anywhere profile | 7 | yes |
| Microsoft Word | Title bar blank | Move | accepted | Anywhere profile | 7 | yes |
| Microsoft Word | Title bar blank | Resize | accepted | Anywhere profile | 6 | yes |
| Microsoft Word | Content centre | Resize | accepted | Anywhere profile | 6 | yes |
| Microsoft Excel | Title bar blank | Move | accepted | Anywhere profile | 7 | yes |
| Microsoft Excel | Title bar blank | Resize | accepted | Anywhere profile | 7 | yes |
| Microsoft Excel | Content centre | Resize | accepted | Anywhere profile | 7 | yes |

- Every point was accepted, including the file item, the document body, the web page and the worksheet cell. This is the intended
  behaviour of the switch, and it means Alt + click in those places no longer reaches the application.
- **Microsoft Edge, content centre:** the point was on a first-run bubble that cannot be resized, so it was refused for that reason.
- **Rebuilt Setup, verified as an upgrade:** installed over the user's existing current-user install while it was stopped. Exit code 0, all
  274 files identical to the new payload, uninstall entry and auto-start value present, app restarted to the tray. The switch shows on the App
  exceptions page, off by default. The warning text that appears when it is switched on has not been seen on screen.
- **Not re-verified on the rebuilt packages:** a fresh install, uninstall, and the portable ZIP.
### Maximized windows (added 2026-11-07)

Reported: WindowFlex did not work in Brave. Cause: the Brave window was maximized, and maximized windows were ignored by default. Brave was not
elevated and its title row reports a normal drag region. Maximized windows now restore and follow the cursor by default.

Tested with every application maximized. Brave ran on a throwaway profile; the user's own Brave was not touched.

| Application | Point | Gesture | Decision | Reason | Decision ms | Window changed |
|---|---|---|---|---|---|---|
| File Explorer | Title bar blank | Move | accepted | Non-client drag region (child window); restored | 9 | yes |
| File Explorer | Title bar blank | Resize | accepted | Non-client drag region (child window); restored | 7 | yes |
| File Explorer | Content centre | Resize | accepted | UI Automation safe region; restored | 11 | yes |
| File Explorer | File item | Resize | refused, click replayed | UI Automation refused or timed out; still maximized | 7 | no |
| Notepad | Title bar blank | Move | accepted | Non-client drag region; restored | 27 | yes |
| Notepad | Title bar blank | Resize | accepted | Non-client drag region; restored | 5 | yes |
| Notepad | Content centre | Resize | refused, click replayed | UI Automation refused or timed out; still maximized | 38 | no |
| Microsoft Edge | Title bar blank | Move | accepted | Non-client drag region; restored | 11 | yes |
| Microsoft Edge | Title bar blank | Resize | accepted | Non-client drag region; restored | 7 | yes |
| Microsoft Edge | Content centre | Resize | refused, click replayed | Web content; still maximized | 7 | no |
| Brave | Title bar blank | Move | accepted | Non-client drag region; restored | 6 | yes |
| Brave | Title bar blank | Resize | accepted | Non-client drag region; restored | 7 | yes |
| Brave | Content centre | Resize | refused, click replayed | Web content; still maximized | 7 | no |
| Google Chrome | Title bar blank | Move | accepted | Non-client drag region; restored | 5 | yes |
| Google Chrome | Title bar blank | Resize | accepted | Non-client drag region; restored | 6 | yes |
| Google Chrome | Content centre | Resize | refused, click replayed | Web content; still maximized | 7 | no |
| Visual Studio Code | Title bar blank | Move | accepted | User safe zone; restored | 7 | yes |
| Visual Studio Code | Title bar blank | Resize | accepted | User safe zone; restored | 7 | yes |
| Visual Studio Code | Content centre | Resize | refused, click replayed | Web content; still maximized | 6 | no |
| Microsoft Word | Title bar blank | Move | accepted | Non-client drag region; restored | 7 | yes |
| Microsoft Word | Title bar blank | Resize | accepted | Non-client drag region; restored | 4 | yes |
| Microsoft Word | Content centre | Resize | refused, click replayed | UI Automation refused or timed out; still maximized | 46 | no |
| Microsoft Excel | Title bar blank | Move | accepted | Non-client drag region; restored | 2 | yes |
| Microsoft Excel | Title bar blank | Resize | accepted | Non-client drag region; restored | 6 | yes |
| Microsoft Excel | Content centre | Resize | refused, click replayed | UI Automation refused or timed out; still maximized | 28 | no |

- The Brave rows match Chrome and Edge. Brave also passed unmaximized: title bar move and resize accepted, web content refused.
- Desktop tests now include restore-and-follow, Esc maximizing the window again, and Ignore leaving the window maximized:
  11 of 11 passed in each of 5 consecutive runs.
- Two defects found and fixed: the restored window did not land under the cursor because the engine read the rect before the asynchronous restore
  finished; and a release during the restore left the window at its old normal position.
- **Settings migration:** settings files saved before this change contain "Maximized": "Ignore" as their default, so the new default would never
  apply. Schema 1 files with Ignore are moved to RestoreAndContinue once; an Ignore saved by schema 2 stays. Covered by unit tests. The user's settings
  file was not changed by the update, and the migrated value was not read back from the running interface.
- **Interference between two WindowFlex instances:** while the user's installed copy was running, some test gestures got no decision. Its hook,
  reinstalled every 60 s, was called before the test's hook, took the click, and its replays carry the shared signature that the test hook ignores.
  With the user's copy stopped, none of 2 full compatibility runs and 5 desktop runs had a missing decision. Real-input tests now skip while another
  WindowFlex runs. One instance per user session is enforced, so this does not occur in normal use.
- **Known defect, not fixed:** combo box items report their class name, not their text, to UI Automation, so screen readers cannot read the options.
### Snapping and visual feedback (1.2.0, tested 2026-12-26)

| Test | Result |
|---|---|
| Unit tests (snapping, zones, settings), 17 new | 283 of 283 passed |
| Desktop tests, 4 new: left-edge release gives the left half, magnetic edge, Shift moves freely, resize label shows the visible size | 15 of 15 passed, in each of 2 runs |
| Screenshots taken during the tests | Resize arrow and the label "566 × 423" next to the cursor; translucent blue preview over the left half |
| Real-application test | Same results as 1.1.0 in all 8 applications. Run before the overlay fix below, which does not touch that path |

- **Defect found and fixed:** the overlay's window class is registered once per process but was bound to the first overlay's
  callback. A second engine in the same process crashed it (callback on a garbage-collected delegate). The window procedure is
  now static and routes each window to its overlay; windows are destroyed on dispose. The app creates one engine, so this would
  not show in normal use; the test suite, which creates many, found it.
- **Test environment:** desktop runs while the user was using the computer (Discord, Steam and Brave starting) gave unreliable
  results. The passing runs above were made with the computer left alone.
- **Not tested:** snapping across multiple monitors and at scaled DPI (unit tested only), snapping to other windows by hand, and the
  cursor scheme being restored after a crash in the middle of a drag (the reload at start is in code only).
### Double-click maximize (1.3.0, tested 2026-12-26)

| Test | Result |
|---|---|
| Unit tests (double-click detection, setting), 5 new | 288 of 288 passed |
| Desktop tests, 2 new: double-click maximizes and again restores; a single click leaves a maximized window maximized | 17 of 17 passed, in each of 2 runs, with the computer left alone |
| Real-application test with every window maximized | Title-bar drags restored and moved the window in all 8 applications; content points refused as before |

- **Behaviour change:** a maximized window is restored only once the press turns into a drag (beyond the system drag threshold).
  A plain Alt + right click no longer restores it, and edge zones apply only after a real drag.
- **Test tool fix:** the compatibility test moved the cursor with `SetCursorPos`, which produces no mouse-hook event, so the engine never
  saw a drag and the first maximized run reported "still maximized" everywhere. It now moves through `SendInput`, as a real mouse does
  and as the desktop tests already did; with that, all title-bar drags restored the window.
- **Not tested:** double-click with a changed move button or modifier, and on windows without a maximize button (they are left alone by design).
### Undo and pause shortcuts (1.4.0, tested 2026-12-26)

| Test | Result |
|---|---|
| Unit tests, 9 new. Four use a real window without mouse or keyboard input: undo after move and resize, after maximize, back to maximized, closed window | 297 of 297 passed |
| Shortcut registration through Windows: both held while enabled, only pause held while paused, message reaches the right action, a taken combination is reported | Passed, with a separate check program |

- **Not run:** the 2 new desktop tests (undo after real drags and after a double-click) and the other desktop tests, because the installed
  WindowFlex was running. Pressing the real keys, the tray notification, undo of edge zones and undo across monitors are also untested.

## Not tested

| Requirement | Status |
|---|---|
| Siemens TIA Portal | Not installed here. **Untested.** Its custom-drawn editors are the likeliest place for a wrong accept |
| PowerPoint and WPF applications | Untested |
| Multiple monitors | Only one monitor here. Geometry is unit tested with simulated layouts, not on real displays |
| DPI 125% to 200% | The machine ran at 100%. Scaling is unit tested only |
| Windows 10 | Untested |
| Clean PC without .NET | **Untested.** This PC has the SDK. The payload does contain its own runtime (`hostfxr.dll`) |
| Other user accounts, all-users install | Untested. Only current-user install was run |
| Setup with its wizard, including the close-the-app prompt | Untested. Only silent runs |
| Explorer restart, tray icon returning | Untested, since restarting Explorer would disturb the desktop. The design relies on WinForms `NotifyIcon` handling `TaskbarCreated` |
| Tray icon and menu | Not exercised directly |
| Lock screen, UAC prompt or sleep during a drag | Untested. The failsafes exist in code only |
| Swapped mouse buttons | Untested. The replay swap in `InputNative.Replay` rests on an unverified assumption about how the hook reports buttons |
| Elevated target windows | Untested |
| Symmetric resize, user-defined zones through the interface | Untested end to end |
| Long-running stability | Untested. The longest run was minutes |
| Physical mouse | Not used by these tests. Try it by hand |

## Defects found and fixed

| Defect | How it was found | Fix |
|---|---|---|
| Hook stopped responding after a refused gesture | Real-application test | `SendInput` moved off the hook thread. The cause was inferred from this fix making the failure disappear, then guarded by a regression test of 15 replays |
| Gestures randomly ignored | Desktop test instrumented with counters | Held buttons now tracked from the hook's own events |
| Explorer title bar refused | Hit-test scan | The child window at the point is queried too |
| Stray right-button release after a cancelled drag could open a context menu | Code review | The release is now swallowed once |
| Window could be moved above the screen, losing its title bar | Code review | The top edge stays on the work area |
| 263 MB working set | Measurement | Single-file compression removed, memory trimmed after closing the window |
| Dark theme unreadable: light cards with white text | Screenshot | Replaced system brushes with Fluent theme brushes |
| Chromium refused on all client area through UIA, which also switched on browser accessibility mode | Code review | Chromium client area refused before UIA |

## Test incident

During development, desktop tests ran before they had a guard, and some clicks missed the test window. At least one Alt + left click
reached each of **Brave** and **Claude**, and one Alt + right click reached **reliccardinal.exe**, at the points that test was using on
screen. No effect was seen or checked for in those applications. The tests now send nothing unless the cursor is verifiably on their own
window, and release only what they pressed.

## Reproduce

```bash
dotnet test tests/WindowFlex.Tests --filter "Category!=Desktop&Category!=Compat"
```

Real-input tiers need `WINDOWFLEX_DESKTOP_TESTS=1` with `Category=Desktop`, or `WINDOWFLEX_COMPAT_REPORT=<file>` with `Category=Compat`.
Do not use the mouse while they run.
