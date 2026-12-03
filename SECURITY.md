# Security policy

WinKnotch is a Windows desktop overlay in beta. Source availability, checksums, and code signing help establish provenance; none is a guarantee that software is free of vulnerabilities.

## Current status

- A development build was detected by Bitdefender as `IL:Trojan.MSILZilla.273240`. The associated PowerShell test process was also blocked.
- A local file exception allowed development to continue. This is **not** a clean antivirus test or vendor clearance.
- Bitdefender confirmed the submitted build clean on November 29, 2026, under case 1011772517. Its SHA-256 is `2cbc911229fa64695182817641ffe25181f5bb19129020e2f2c1ff3b882e0297`. Later builds are not covered by that verdict. No independent security audit has been performed.
- Current development binaries are unsigned. Signing and clean-machine validation remain incomplete; this is an experimental prerelease.
- See [the review record](security/REVIEW.md) and [privacy and storage details](PRIVACY.md) for the evidence and remaining work. Decisions apply only to the exact reviewed file hash.

Do not disable antivirus protection to install WinKnotch. Report a detection with its file hash, detection name, and product version. A local exception does not establish that another computer will accept the application.

## Report a vulnerability privately

Use [GitHub's private vulnerability reporting](https://github.com/Ego-tistic/winknotch/security/advisories/new). Include the affected version, reproduction steps, impact, and relevant logs with personal details removed. Do not post credentials or private notes in a public issue.

The development branch receives fixes first. Historical beta downloads may not contain current fixes; no guaranteed response time or commercial support is offered.

## Permissions and behavior

The app uses ordinary Windows user permissions. It does not request administrator access, install a driver or Windows service, or implement an automatic updater.

| Capability | Purpose and scope |
| --- | --- |
| Desktop sampling | Samples the rectangle behind the overlay for its glass effect. Pixels are processed in memory; the reviewed app source does not save or upload them. |
| Windows media sessions | Reads title, artist, artwork, playback state, and timing, and sends playback commands. |
| Player UI automation | Reads and invokes Apple Music/Spotify controls for favorites and supported seeking behavior. This depends on the player exposing the expected accessibility elements. |
| Global shortcuts and pointer state | Registers tab/recovery shortcuts and checks modifier keys and mouse buttons. A background mouse listener supports outside-click dismissal. The app does not record typed text or keep a keystroke history. |
| App discovery | Enumerates Windows app registrations and Start-menu shortcuts. Launching an app requires a user action. Existing windows may be brought to the foreground. |
| Downloads | Lists recent files in the system Downloads folder. Opening a file is an explicit user action and may launch a program associated with that file. Downloaded files are not automatically executed or declared safe. |
| Audio output | Enumerates active outputs and changes Windows' default output only when a device is selected. The switching interface is Windows-specific and may fail on unsupported systems. |
| Startup | An optional setting writes the app path to the current user's Windows Run key. It can be turned off in Settings. |
| Controller | Optional polling of Xbox-compatible controller state for media controls. |

## Local data and network behavior

See [PRIVACY.md](PRIVACY.md) for storage locations and deletion instructions. The reviewed app source contains no HTTP client, socket connection, telemetry upload, account login, or cloud-sync implementation. Windows and media applications used by WinKnotch can have their own network behavior and privacy policies.

## Code signing policy

Release signing must identify the real publisher and use an approved signing service or a certificate with a trusted chain and code-signing usage. Private keys and signing credentials must never be committed. Self-signed certificates must not be presented as publicly trusted signatures.

Signing keys and identities are not currently provisioned. The repository must not display a signing or security-review badge until it links to verifiable evidence for the released artifact. Signing does not automatically resolve malware detections.
