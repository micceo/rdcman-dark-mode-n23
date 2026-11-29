# Changelog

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
