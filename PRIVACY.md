# Privacy and local storage

This statement describes the WinKnotch Windows source updated on November 30, 2026. It is not an independent audit or a statement about other programs on the computer.

WinKnotch does not implement analytics, advertising, a remote account, cloud notes, or automatic file uploads. The reviewed source does not create outbound HTTP or socket connections.

## What the app reads

- Windows media-session metadata, artwork, and playback timing.
- Relevant accessibility controls in Apple Music or Spotify for favorites and seeking.
- A desktop rectangle behind the island to draw the glass effect. Captured pixels remain in memory and are not saved by the app.
- Mouse position, mouse-button states, configured shortcut/modifier keys, and optional controller input. It does not collect typed text outside its own input controls.
- App registrations, Start-menu shortcuts, system audio outputs, and battery state.
- Names, sizes, modification times, and shell icons of recent files in Downloads. Listing a download does not read or upload its contents. Opening it is a separate user action.
- Clipboard text is captured automatically while WinKnotch runs. History holds up to 30 entries in memory, is never written to disk, and clears on exit. Clear removes history from WinKnotch without clearing the system clipboard. Standard clipboard exclusion markers are respected when supplied by the copying app, but copying apps do not always mark sensitive text; quit WinKnotch before copying secrets you do not want it to retain.
- File paths explicitly dropped onto the file shelf. The shelf holds at most 50 paths in memory, does not relocate originals, and clears on exit. Dragging a file into another app gives that app access to the file through Windows drag-and-drop.
- The default microphone's volume and mute state. WinKnotch changes them only through the microphone controls; it does not record microphone audio.
- Accessible queue rows in the current media player's queue view when the queue bubble is opened or refreshed. Queue availability depends on what the player exposes.

## What the app stores

| Location | Contents |
| --- | --- |
| `HKCU\Software\BezelPlayer` | Appearance and input settings, selected apps, app order, folders, and named layouts. The legacy key name preserves existing settings. |
| `%LOCALAPPDATA%\WinKnotch\notes.txt` | Quick notes as plain UTF-8 text, saved locally. Notes are not encrypted by WinKnotch. |
| `%LOCALAPPDATA%\WinKnotch\IconCache` | Cached PNG app icons. |
| `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\BezelPlayer` | The app path, only when Start with Windows is enabled. |

Treat notes like any other local text document: another process or user with access to your account's files may be able to read them. Avoid storing passwords or recovery keys there.

## Removal

Turn off **Start with Windows**, quit the app, and delete its executable to remove the portable app. To remove its saved data as well, delete the `BezelPlayer` registry key and the `WinKnotch` local-data folder listed above. Deleting saved data also deletes notes, selected apps, folders, and layouts; back up anything you want to keep first.

No antivirus exclusion is part of installation. If you manually added one during troubleshooting, remove it from your antivirus settings when it is no longer needed.
