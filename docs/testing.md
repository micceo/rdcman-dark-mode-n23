# Test bench

## 0.2.5-n23

Status: 2026-12-02.

- RDCMan 3.23 asks "There are active connections. Are you sure?" in `MainForm.AnyActive`, called first in `DoExit` from `MainForm.OnClosing`, whenever the Connected group has nodes. No RDCMan setting controls it. `AnyActive` runs before RDCMan calls the plugin's `Shutdown`, so the dialog hook is still installed.
- WinForms `Form.WmClose` handles `WM_QUERYENDSESSION` like `WM_CLOSE` (close reason `WindowsShutDown`), so the question also appeared on a Windows log off, restart or shut down.
- Automated checks added: the question is shown on a normal exit by default; during a `WM_QUERYENDSESSION` sent to the main form it is answered Yes and never becomes visible, and the session end is not cancelled; other message boxes are still shown; after `WM_ENDSESSION` FALSE the question is shown again; the menu option answers it on a normal exit, is saved and read back at `PreLoad`, and turning it off shows the question again. The session end check fails when the hook does not call `EndDialog`.
- Confirmed by the user in a real RDCMan 3.23 session: with the menu option checked, RDCMan closes without the question, and the option is kept after a restart of RDCMan. A real Windows log off has not been tried yet.

## 0.2.4-n23

Status: 2026-11-29.

- RDCMan 3.23 sets no `NodeFont` and no `DrawMode` on its server tree, so the plugin's bold `NodeFont` does not conflict with it.
- Setting `TreeNode.NodeFont` only invalidates the node: the native label keeps the width measured for the tree font, so bold text is clipped at the end. Assigning `Text` again sends `TVM_SETITEM`, which measures the label again.
- Automated checks added: all nodes of the selected server are bold and other nodes are not; a font set by someone else is left alone; the bold label is at least as much wider as the bold text needs (this check fails without re-assigning `Text`); the label shrinks back when the selection moves; shutdown removes the bold fonts.
- Confirmed by the user in a real RDCMan 3.23 session, in Dark and Light: the selected server's nodes are bold and green, the text is not clipped, and the previous nodes return to normal when another node is selected.

## 0.2.3-n23

Status: 2026-11-29.

- Server images in 3.23: `RdcTreeNode.ChangeImageIndex` sets `ImageIndex` to the plain state (3 Connected) and `SelectedImageIndex` to the selected state (4 ConnectedSelected); `ServerRef` copies both from its `Server`. TreeView shows the selected image only on the selected node. The status sort (`ServerTreeSortComparer`) compares `TranslateImage(ImageIndex, false)`, so a node showing image 4 still sorts as 3.
- The plugin reads the mapping from RDCMan's `ServerTree.TranslateImage` (internal type, read through reflection). The test host could read it from RDCMan 3.23.
- Automated checks added: all nodes of the selected server get the selected image and other servers keep theirs; moving the selection or selecting a group restores them; shutdown restores the plain images; a mouse release outside OK and Enter in an open drop-down list start no confirmation batch; an exception inside the message filter is contained and the dialog is restored; the DLL carries a version.
- Confirmed by the user in a real RDCMan 3.23 session: the selected server is green in Connected, in smart groups and in its own group, and turns blue again when another node is selected.

## 0.2.2-n23 (fork for RDCMan 3.23)

Status: 2026-11-29.

### Environment

- RDCMan 3.23.0.0, a .NET 10 single-file bundle. Build references were extracted from that EXE with `tools/Build.ps1`; the EXE was not changed.
- Tests ran on the WindowsDesktop .NET 10 runtime, on a display with 125 % scaling (120 DPI).
- The test host now uses `HighDpiMode.PerMonitorV2`, the same DPI mode RDCMan 3.23 sets at startup.

### How the 3.23 regressions were analysed

RDCMan's dialog classes were inspected read-only through .NET reflection and IL decoding; no decompiler was installed. Findings:

- Options (`GlobalOptionsDialog`), Default connection settings (`DefaultGroupPropertiesDialog`) and the smart group dialog (`SmartGroupPropertiesDialog`) all derive from `TabbedSettingsDialog : RdcDialog : Form`. `RdcDialog._acceptButton` still exists. OK and Cancel are placed below the TabControl, directly on the dialog.
- OK did not close dialogs on mouse click: `Button.OnMouseUp` (identical in .NET 8 and 10) raises `Click` only when `WindowFromPoint` returns the button. The confirmation batch ran before the button handled the mouse release and hid the button from hit testing in two ways (both measured): `Opacity=0` (a layered window with alpha 0 is skipped; alpha 1/255 is not) and `WM_SETREDRAW FALSE` sent to the button itself, which clears `WS_VISIBLE`. The first 0.2.2-n23 build fixed only the opacity and still failed in real RDCMan.
- Verified end to end: RDCMan's own `TabbedSettingsDialog` with its real OK handling, on screen at alpha 1/255, with a mouse click posted to the OK button. Before the fix the dark dialog stayed open and `Click` never fired; after it, the dialog closes with `DialogResult.OK` in light and dark mode.
- OK/Cancel hidden in the smart group dialog: switching `TabControl.DrawMode` recreates the handle and marks the TabControl's size as requiring scaling. The smart group page re-runs auto-scaling after the dialog is shown, so at 120 DPI the TabControl grew from 650×438 to 812×548 and covered the buttons. Reproduced by opening RDCMan's real `SmartGroupPropertiesDialog` off-screen in light and dark mode.
- Server tree images in 3.23: 0–4 connection states, 5 Group, 6 GroupConnecting, 7 SmartGroup, 8 File (`RdcMan.ImageConstants`). In 3.12, 6 was SmartGroup.

### Automated checks added

- The confirming dialog keeps a non-zero layered alpha, both for validation and for mouse release, and the OK button stays visible to Windows (`IsWindowVisible`) while other controls are frozen.
- A dark TabControl keeps its size when its dialog re-runs auto-scaling (fails without the fix at 120 DPI).
- Disposed controls are removed from the tracking list.
- The `_acceptButton` lookup is cached per type, including types without the field.
- Exactly one `UserPreferenceChanged` subscription while running, none after shutdown.
- Enter on another focused button does not start a confirmation batch.
- The group and smart group images are replaced at the indexes RDCMan reports, and all other images are left unchanged.
- English and German menu texts by UI culture.

Confirmed by the user in a real RDCMan 3.23 session on 2026-11-29: OK closes Options, and OK/Cancel are visible and work in the smart group dialog. Not yet done: re-testing against 3.12.

## v0.1.0 (upstream)

Status: 2026-10-06.

### Integrity and interface

The published plugin DLL was originally built against the unchanged RDCMan 3.12 assembly. It uses `IPlugin`, `IPluginContext`, `IMainForm`, `IUndockedServerForm` and `IServerTree` from RDCMan's MEF plugin interface. These method contracts were compared statically in 3.12 and 3.21 and are identical. Both versions look for `Plugin.*.dll` in the program folder.

RDCMan 3.12 contains .NET 8; the tested 3.21 contains .NET 10.0.11. The additional 3.21 test ran with its extracted assembly under WindowsDesktop .NET 10.0.12. The existing v0.1.0 DLL was loaded unchanged.

No EXE, IL or memory patches are used. Color changes of the original server tree and server labels are compensated through UI color change events. The application's readonly color fields are not overwritten. The plugin code has no `.rdg` file access and no connection commands.

### Successful isolated tests

- `DirectoryCatalog("Plugin.*.dll")`, MEF export and plugin lifecycle.
- Light/Dark/System including simulated automatic Windows color changes.
- Repeated switching and restoration of colors, inherited color values, FlatStyle, DrawMode, OwnerDraw and menu renderer.
- New controls/dialogs and dynamic submenus.
- Compensation of simulated focus color changes and AxHost exclusion.
- Saving and loading the selection through plugin XML.
- Shutdown and removal of the plugin's own menu.
- Visual check of test images.

The test windows are synthetic. The tests do not run real RDCMan connections, server objects or `.rdg` load/save operations. Use with 3.12 and startup with 3.21 were additionally confirmed by the user; this is not a full RDP regression test.

### Limitations

Native system dialogs, the tray context menu, some system surfaces and title bars are not confirmed fully dark. New windows can show a light first frame. The project does not assess or fix RDCMan version issues such as drive redirection or console connections.
