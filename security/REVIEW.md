# Maintainer review record

Date: November 29, 2026. Scope: Windows application source, build scripts, and release workflow in this repository. This is a maintainer review, not an independent penetration test, certification, or guarantee.

## Known detection

Bitdefender quarantined the earlier development executable as `IL:Trojan.MSILZilla.273240`. The preserved original sample has SHA-256:

```text
6e7db72d3e1881ebb2b3836a9f70da7be73110ddf80ac311fa0ddac331ff748c
```

The original sample is 236,544 bytes. Its exact source tree was not committed at build time, so an exact source-to-binary provenance claim cannot be made for that historical file. A later build or source edit has a different hash and must not inherit a clearance for this sample.

The related PowerShell test script was reported as `Atc4.Detection`. That test loaded the overlay assembly into the PowerShell process. This correlation does not establish the precise cause of either detection. Do not solve it by excluding PowerShell from protection.

## Findings and changes

| Area | Finding | Action |
| --- | --- | --- |
| Native library loading | Windows DLL imports previously used the default search policy. | Restricted P/Invoke library lookup to System32 with `DefaultDllImportSearchPaths`. This reduces adjacent-DLL loading risk without removing features. |
| App network behavior | No app-side HTTP/socket client or upload implementation found in the reviewed source. | Documented the scope and the separate behavior of Windows/media apps. This was a source inspection, not network-capture proof. |
| Commands and file opening | App/file launch uses explicit user selections and shell associations; no app-side PowerShell or command-shell execution was found. | Documented that opening a download can execute associated software and is not a safety verdict. |
| Desktop and accessibility APIs | Live desktop sampling, modifier/button polling, raw mouse dismissal, and player UI automation are present. | Kept the requested features and disclosed them. No specific feature is claimed to be the confirmed detection trigger. |
| Local persistence | Notes are plain text; settings, folders, layouts and optional startup are per-user. | Added storage/deletion documentation and an explicit note-encryption limitation. |
| Build dependencies | App compilation references Windows/.NET libraries; there are no NuGet app dependencies. CI action tags were mutable. | Builds use the checked-in script. Release downloads include SHA-256 checksums; build provenance automation is not implemented. |
| Signing | No usable code-signing certificate was found in the developer user's certificate store. | No signing certificate is provisioned; development and beta binaries remain unsigned. |
| Release validation | Development machine has an antivirus exception. | Such runs are not accepted as clean antivirus results. Clean-machine validation without an exception is still outstanding. |

## Status

- Original detection independently confirmed from Bitdefender's quarantine UI.
- Source review performed and native lookup hardened.
- Vendor review: **submitted build confirmed clean**, case **1011772517**, November 29, 2026. The maintainer supplied the support email. Reviewed SHA-256: `2cbc911229fa64695182817641ffe25181f5bb19129020e2f2c1ff3b882e0297`. This is a later sample than the original historical sample above; new builds do not inherit its verdict.
- Trusted signing: **not provisioned**.
- Clean Windows + Bitdefender testing without exceptions: **not yet performed**.
- Functional UI checks are separate from security validation. A running app is not evidence that antivirus accepts it without exclusions.

Before a public release, record the exact signed artifact's hash, vendor case/decision, clean-test environment and outcome, and provenance verification. Do not silently update a reviewed executable afterward.
