# RDCMan Dark Mode for RDCMan 3.23

![RDCMan Dark Mode – main window and server tree](docs/images/rdcman-dark-overview.png)

![RDCMan Dark Mode – server overview](docs/images/rdcman-dark-server-tiles.png)

A separate dark mode plugin for Microsoft Sysinternals **Remote Desktop Connection Manager (RDCMan)**, in German **Remotedesktop Verbindungs-Manager**. The original EXE stays unchanged and keeps its signature.

**This is a fork of [kulmi84/rdcman-dark-mode](https://github.com/kulmi84/rdcman-dark-mode), adapted for RDCMan 3.23.** Upstream v0.2.1 was tested against RDCMan 3.12. The changes in this fork were made with the help of Claude, Anthropic's AI assistant. See [CHANGELOG.md](CHANGELOG.md) for what changed in each n23 version.

**Light · Dark · Use Windows setting**: switch in the **Appearance** menu. "Use Windows setting" follows the Windows app color mode.

## Changes in 0.2.5-n23

- RDCMan no longer stops a Windows log off, restart or shut down with "There are active connections. Are you sure?" The plugin answers Yes before the question is shown.
- New option in the **Appearance** menu: "Don't ask about active connections on exit" skips the question when you close RDCMan yourself too. It is off by default and saved with the theme setting.

## Changes in 0.2.4-n23

- Every node of the selected server also has a bold label, in Dark and Light. The label is measured again, so the bold text is not clipped.

## Changes in 0.2.3-n23

- Every node of the selected server shows the selected image (green when connected), so the same server in Connected, a smart group and its own group is highlighted alike. Before, only the selected node was green.
- A dialog no longer blinks when the mouse is released outside OK, or when Enter closes an open drop-down list.
- An error in the plugin's message filter is logged instead of reaching RDCMan's message loop.
- The DLL carries its version (`[Reflection.AssemblyName]::GetAssemblyName(path).Version` shows 0.2.3.0).

## Changes in 0.2.2-n23

- OK closes Options and Default connection settings again when clicked with the mouse in dark mode.
- OK and Cancel are visible in the smart group dialog in dark mode at display scaling above 100 %.
- Smart groups get the modern folder icon in RDCMan 3.23 (the image order changed in 3.23).
- System mode reacts to Windows color mode changes without polling, and a missing registry value means light.
- Menu texts are English, or German when the Windows display language is German.

## Installation

1. Use an original RDCMan **3.23**. [Official Microsoft download](https://learn.microsoft.com/en-us/sysinternals/downloads/rdcman).
2. Download [`dist/Plugin.RDCManTheme.dll`](dist/Plugin.RDCManTheme.dll) (built against RDCMan 3.23), or build it from source (see below).
3. Close RDCMan, place the DLL directly next to `RDCMan.exe`, then start RDCMan and choose a mode in the **Appearance** menu.

Dark is selected on first start. The choice is stored in RDCMan's existing global plugin settings. To use it on other computers, copy the EXE and the plugin DLL together. No extra theme DLL or runtime installer is needed.

The plugin DLL is unsigned. SHA-256 of the 0.2.5-n23 DLL in `dist/`:

```text
6C8327D978480620A753AD2CC1D16029AE5AD564762CA5C64767EE84C770EDC2
```

Builds are not byte-identical, so a DLL you build yourself has a different hash; the build script prints it.

## Features

- Main window, server tree, menu bar, context menus and dynamic submenus.
- RDCMan's own dialogs and settings, tabs, input fields, buttons, group boxes and list headers.
- New controls and windows are themed as they appear, and focus-driven color changes are compensated.
- Dark scrollbars in multiline text fields and gray tab and text field borders.
- Light outline folder icons in KeeTheme style for groups and smart groups (smart groups with a yellow filter funnel); server and connection state images are kept.
- Every node of the selected server shows RDCMan's selected image and a bold label, not only the selected node (in Light too).
- Original colors, folder icons and drawing styles are restored when switching to Light.
- RDP/AxHost controls and their child controls are excluded.
- RDCMan's exit question about active connections is answered Yes during a Windows log off, restart or shut down, and on every exit when "Don't ask about active connections on exit" is checked. Other questions are left alone.

Palette: background `#1E1E1E`, panels `#252526`, menus `#2D2D30`, text `#F1F1F1`, inactive text `#BEBEBE`.

## Settings and theme selection

![Server settings with dark scrollbars](docs/images/server-properties-dark.png)

![Theme selection menu](docs/images/theme-selection-dark.png)

The screenshots are from upstream and show the German menu texts.

## Compatibility and test status

| Version | Testing |
|---|---|
| 3.23 / .NET 10 | 0.2.5-n23: built against 3.23, isolated tests including RDCMan's per-monitor DPI mode at 125 % scaling, and RDCMan's own smart group dialog opened off-screen in light and dark mode. Confirmed in a real RDCMan 3.23 session: OK in Options and the smart group dialog, folder icons, and the selected server images and bold labels in Dark and Light, and the exit question skipped with the menu option, which is kept between starts. Skipping it during a Windows log off is covered by the test host only. |
| 3.12 / .NET 8 | Upstream v0.2.1: isolated theme tests and RDCMan's own TabbedSettingsDialog class; opening and saving dialogs confirmed flicker-free by the upstream author. Not re-tested for the n23 versions. |
| 3.21 / .NET 10 | Upstream v0.1.0 only. |

The test host checks MEF discovery, the plugin lifecycle, repeated switching, restoration of the original look, new windows and controls, dynamic menus, AxHost exclusion, plugin XML and simulated Windows color mode changes. Real RDP connections and `.rdg` round trips are not tested in the test host. The plugin does not fix connection problems in RDCMan.

Native Windows file dialogs, system message boxes, some system surfaces and the tray context menu are not confirmed fully dark. Title bars depend on the Windows version and desktop style. RDCMan's own settings dialogs are shown in dark mode only after they are built and synchronously repainted. While a dialog is being confirmed it is kept invisible (alpha 1/255, with the OK button left redrawing so it still receives the click); if validation fails, it is shown again after a dark repaint. Light RDP display surfaces while connecting and the light first frame when the unchanged EXE starts are separate issues and are not fixed. [More test information](docs/testing.md).

## Building from source

Requirements: Windows, **PowerShell 7** and an original RDCMan EXE. No SDK or Python is needed for the build script.

```powershell
pwsh -File ./tools/Build.ps1 -RdcManExe "C:\Tools\RDCMan-3.23\RDCMan.exe"
```

The script reads the .NET bundle statically, extracts build references to `build/refs` and compiles with the Roslyn compiler included in PowerShell. Output: `build/Plugin.RDCManTheme.dll`. The EXE is neither started nor changed. A build against 3.23 targets its .NET 10 runtime.

```powershell
pwsh -File ./tools/Build.ps1 -RdcManExe "C:\Tools\RDCMan-3.23\RDCMan.exe" -Test
```

`-Test` builds and starts only its own test windows outside the visible desktop. It does not run RDCMan's Main or any connection code. Running the test also requires an installed WindowsDesktop .NET runtime matching the chosen version. Output: `build/plugin-test-result.txt` and test images. Some checks only take effect with display scaling above 100 %.

## Removal

In the Appearance menu choose **Disable for uninstall**, close RDCMan normally and then remove the plugin DLL. That way no plugin entry is saved on a normal save or exit that could later trigger a warning about a missing plugin.

## Development

`src/Plugin.cs` contains the MEF/RDCMan integration, `src/Theme.cs` the reversible theming and `tests/PluginTest.cs` the isolated test host. Please test changes in both theme modes and with restoration to Light. In bug reports, include the RDCMan and Windows versions, the selected mode, the display scaling and the affected dialog; remove server names and credentials from screenshots first.

## License

This standalone plugin is licensed under the [MIT License](LICENSE). Microsoft RDCMan and Microsoft's libraries are not covered by this license and are not distributed here. This project is independent of Microsoft.
