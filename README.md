# WinKnotch

A customizable Windows island for music, clocks, timers, and quick app launching.

Licensed under the [MIT License](LICENSE). Copyright © 2026 Ethan Gomez.

Attach it to a screen edge, tuck it into a corner, or let it float. Expand it for controls, then collapse it back into a compact display.

Found a problem? [Report a bug](https://github.com/Ego-tistic/winknotch/issues/new?template=bug_report.yml) or [browse existing reports](https://github.com/Ego-tistic/winknotch/issues).

## Features

- Media controls for players exposing Windows media sessions, including Spotify and Apple Music.
- Album artwork, an animated visualizer, playback seeking, and system volume.
- Clock with expandable stopwatch, countdown timer, and time-of-day alarm controls.
- App drawer with grid, list, and dock views. Choose your apps and bring existing windows to the foreground.
- Dark, light, and custom color themes with a rectangular color picker, brightness control, hex entry, and optional custom text color.
- Adjustable opacity and size, automatic hiding, edge placement, and optional startup at sign-in.
- Smooth scrolling, hover magnification, and animated attachment, detachment, expansion, and collapse, with adjustable animation speed.
- Cursor-responsive glare confined to the top-left and bottom-right corners.
- Background app discovery and cached app icons for a faster app drawer.
- Downloads tab with file icons, recent files, folder shortcuts, and indicators for common browser partial downloads.
- Quick notes tab with automatic local saving.
- Audio output switching beside the media volume controls, plus an active-timer indicator and alarm dismissal in the media view.
- Named app folders in the dock, grid, and list drawer views.
- Saved layouts that restore position, size, opacity, theme, text color, and placement mode.
- Clipboard tab with automatic, memory-only text history and a notepad button that splits Notes out to the right.
- File shelf between Apps and Files: drop files onto the island, then drag them into another app. Originals stay in place.
- Microphone mute and input-volume controls inside the Media audio expansion.
- Focus beside Wake-up with 15-, 25-, and 50-minute sessions, pause/reset, and five-minute breaks.
- Click the battery badge to split off a battery-details bubble with charge, estimated runtime and time to full, health from capacity readings, and power rate when reported. Temperature displays Unavailable because the selected Windows battery-report API does not provide it.
- A small queue button under album artwork opens a separate bubble. It reads accessible queue lists from Apple Music or Spotify when the player exposes them; otherwise it explains how to open the player's queue. Windows media-session metadata alone does not include upcoming songs.

## Run

Download the Windows executable from [Releases](https://github.com/Ego-tistic/winknotch/releases) and place it in a folder on your PC. Double-click it to launch.

The app is portable and unsigned. Settings are stored per Windows account under `HKCU\Software\BezelPlayer`. If startup at sign-in is enabled, keep the executable in the same location.

Developed and tested on Windows 11. Other Windows versions have not been validated.

## Controls

| Action | Control |
| --- | --- |
| Expand | Hover over the island |
| Open settings | Gear button at the bottom right |
| Show Media, Clock, Apps, Shelf, Files, and Clipboard tabs | Menu button at the bottom left; drag tabs to save a different order |
| Adjust volume | Mouse wheel over the island; dedicated scroll areas keep their normal behavior |
| Switch tabs | Hold Shift and scroll, or press Ctrl+Shift while pointing at the island |
| Open a tab from another app | Ctrl+1 Media, Ctrl+2 Clock, Ctrl+3 Apps; automatically collapses after ten seconds |
| Show or hide clock tools | Click the borderless expand/collapse control beneath the clock |
| Move the island | Enable an unlocked placement mode, then hold right-click for half a second and drag |
| Rearrange dock apps | Hold an app for a moment, then drag it left or right. Release to save; Escape cancels. |
| Recover a misplaced island | Ctrl+Alt+I by default; configurable in Settings |
| Quit | Right-click and select Quit |

## Quick tools

**Files** shows the system Downloads folder. Click a finished file to open it, or its folder button to reveal it in Explorer. Common `.crdownload`, `.part`, `.download`, `.opdownload`, and `.tmp` files show an indeterminate progress bar and bytes received. Browser download totals are not available, so these indicators do not claim a percentage or completion time.

**Clipboard** replaces the old Notes tab. Capture starts automatically and retains up to 30 plain-text entries in memory. Click an entry to copy it back, or clear history. Closing WinKnotch clears the history. The notepad icon splits Notes out to the right; existing notes remain in `%LOCALAPPDATA%\WinKnotch\notes.txt` and still save automatically. Notes and Battery return through an hourglass-shaped merge when closed or when you click outside to collapse the parent. Neither leaves a detached collapsed island behind.

**Shelf** is a temporary staging area for up to 50 file paths. Drag files onto the island to open it, then drag a shelf item into another application. Removing an item or clearing the shelf does not delete the original file. Shelf contents clear on exit.

**Focus** is beside Wake-up in the expanded Clock tools. Choose a session length, start or pause it, and reset as needed. At the end it sounds a short notification and prepares a five-minute break; start that break when ready.

Click the little arrow beneath the speaker icon to expand the audio output picker inside the island. Choose a device to switch the Windows default output. An active countdown appears below it; a ringing alarm includes a Dismiss button.

To create an app folder, open the app drawer's settings, type a folder name, and click **+ Folder**. Select that folder and check **In [folder]** beside its apps. Folder tiles appear on Home; deleting a folder keeps its apps available. Apps can belong to more than one folder.

Under **Settings → Saved layouts**, enter a name and click **Save**. Click a saved layout to restore it. Saving with the same name updates it.

## Build

Build on 64-bit Windows with .NET Framework 4.8. No external NuGet packages are needed. The script uses the Windows metadata installed with Windows, or the Windows SDK as a fallback.

```powershell
.\build.ps1
```

The executable is written to `artifacts\WinKnotch.exe`.

## Verification

Run these from the repository root in Windows PowerShell on an interactive Windows desktop:

```powershell
New-Item -ItemType Directory -Force tests/output | Out-Null
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File tests/check-themes.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File tests/check-settings-sliders.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File tests/check-windows-drawer.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File tests/check-dock-order.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File tests/check-app-icon-cache.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File tests/check-clock-and-text.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File tests/check-motion.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File tests/check-smooth-scrolling.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File tests/check-glare-speed.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File tests/check-island-extras.ps1
```

These checks exercise theme contrast and persistence, slider geometry, button magnification, and restoration of an existing minimized window. Settings checks temporarily use the app's registry key and restore its original values afterward. Close the running app before testing.

GitHub Actions builds the Windows executable and makes it available as a build artifact.

## Current limitations

- Media controls and seeking depend on what each player exposes. Apple Music also has a Windows UI Automation fallback.
- The visualizer is animated artwork, rather than a real audio spectrum analyzer.
- Optional controller shortcuts do not prevent a game from receiving the same controller input.
- Exclusive fullscreen games may cover the island. A borderless windowed game is more likely to display it.
- Custom color contrast accounts for opacity using a dark-background estimate; it does not sample every underlying desktop color.

## Project layout

```text
src/        Windows WPF application source
tests/      Interactive Windows verification scripts
build.ps1   Standalone Windows build
```
