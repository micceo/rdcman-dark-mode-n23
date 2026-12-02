# Changelog

## 0.2.5-n23 — 2026-12-02

- Fixed: RDCMan's exit question "There are active connections. Are you sure?" no longer stops a Windows log off, restart or shut down. Windows sends `WM_QUERYENDSESSION`, WinForms handles it like `WM_CLOSE`, and RDCMan then asked the question with nobody there to answer it. The plugin's dialog hook now answers it with Yes during `WM_INITDIALOG`, before the box is shown. `WM_ENDSESSION` with FALSE (session end cancelled) makes RDCMan ask again.
- Added: "Don't ask about active connections on exit" in the Appearance menu answers the same question on every exit. Off by default, saved as `skipExitQuestion` with the theme mode, and turned off by "Disable for uninstall". Other message boxes are left alone.
- Tests: cover both cases, other questions, a cancelled session end and the saved setting.

## 0.2.4-n23 — 2026-11-29

- Changed: every node of the selected server has a bold label, together with the selected image. The label width is measured again so the bold text is not clipped. Fonts set by others are left alone, and the plain labels are restored on shutdown.

## 0.2.3-n23 — 2026-11-29

- Changed: every node of the selected server shows RDCMan's "selected" image (green when connected), not only the selected node. Before, the same server in a smart group or in Connected stayed blue. The images are updated when the selection or a connection state changes, and restored on shutdown; sorting by status is unaffected.
- Fixed: an exception in the plugin's message filter is logged instead of escaping into RDCMan's message loop.
- Fixed: a dialog no longer blinks when the mouse is pressed on OK and released outside it, or when Enter closes an open drop-down list.
- Changed: the DLL carries its version (assembly version 0.2.3.0, informational version 0.2.3-n23). Explorer's file properties still show none, because the build adds no Win32 version resource.
- Tests: cover the changes above; the result line lists what is checked and whether RDCMan's server image mapping could be read. Removed an unused helper.

## 0.2.2-n23 — 2026-11-29

Fork of kulmi84/rdcman-dark-mode for RDCMan 3.23 (.NET 10). Changes made with the help of Claude.

- Fixed: in dark mode, clicking OK in Options and Default connection settings flashed the dialog without closing it. WinForms only raises `Click` when `WindowFromPoint` still finds the button on mouse release, and two things hid it: `Opacity=0` (alpha 0 is skipped by hit testing) and `WM_SETREDRAW FALSE` on the button (it clears `WS_VISIBLE`). The dialog is now kept at alpha 1/255, and the OK button and its parents keep redrawing during confirmation.
- Fixed: OK and Cancel were hidden in the smart group dialog in dark mode at display scaling above 100 %. Switching the TabControl to owner draw no longer makes RDCMan's later auto-scaling grow the TabControl over the buttons.
- Fixed: System mode treated a missing `AppsUseLightTheme` registry value as dark; it is now light.
- Fixed: a failing dialog hook (`SetWindowsHookEx`) no longer throws out of `PreLoad`; it is logged and theming continues without it.
- Fixed: smart groups get the modern folder icon in 3.23. Folder image indexes are read from RDCMan's `ImageConstants` instead of assuming the 3.12 order, which in 3.23 replaced the GroupConnecting image instead.
- Changed: the smart group folder shows a yellow filter funnel, like RDCMan's own icon, instead of a small blue dot that was hard to see at 16 px.
- Changed: System mode follows Windows color mode changes through `SystemEvents.UserPreferenceChanged` instead of a 500 ms timer; the event is unsubscribed on shutdown.
- Changed: Enter starts the confirmation batch only when it reaches the OK button, not when another button has focus.
- Changed: menu texts and the uninstall message are English by default and German for a German UI culture.
- Internal: disposed controls are pruned from the tracking list; the `_acceptButton` lookup is cached per dialog type.
- Tests: the test host runs in RDCMan's per-monitor DPI mode and covers the fixes above.
- Docs: README, CHANGELOG and testing notes translated to English.
- Not re-tested against RDCMan 3.12 or 3.21.

## 0.2.1 — 2026-10-07

- Fixed white flashing when saving new entries in RDCMan 3.12; confirmed by the user.
- Keep the confirmation dialog transparent during synchronous native paint updates; restore the original visibility if the input is invalid.
- Capture confirmation by mouse, Enter and Space before WinForms processes it.
- Draw tab surfaces and borders directly in dark colors.
- Extended automated checks for validation, input handling and closing. RDP connection logic and the RDG format are unchanged.
- 3.21 not re-tested for this version; light RDP connection surfaces not fixed.


## 0.2.0 — 2026-10-07

- Fixed dialog flicker by showing dialogs only after they are built and synchronously repainted; confirmed in 3.12.
- Dark scrollbars, gray tab and text field borders and KeeTheme folder icons.
- Server and connection state icons are kept; the original look is restored on Light and on shutdown.
- Early theme selection in PreLoad; tests extended with RDCMan's own dialog class.
- Built and tested against RDCMan 3.12. 3.21 not yet re-confirmed for v0.2.0.
## 0.1.0 — 2026-10-06

- Standalone MEF theme plugin for unchanged RDCMan EXEs.
- Light, Dark and Windows setting with restoration of the original look.
- Dark palette for RDCMan's own windows, dialogs, menus and controls.
- Isolated tests with 3.12/.NET 8 and the same DLL with 3.21/.NET 10.
- Build script, source code and isolated test host published.
