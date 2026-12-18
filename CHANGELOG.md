# Changelog

## [4.0.0]

- Hardened direct Wi-Fi service binding so Windows and Android listeners use the active phone-hotspot interface instead of all network interfaces.
- Made Windows Wi-Fi service startup retry when the phone hotspot becomes available and refresh services after network changes.
- Replaced WPF-dependent QR image validation with cross-platform image decoding and removed WPF-based updater error dialogs.
- Improved the Windows layout to adapt between side-by-side and stacked panels when the window is resized.
- Corrected Android version-code generation to prevent collisions between valid semantic versions while staying within Android's version-code limit.
- Added regression coverage for network binding, QR readability, version metadata, and retired UI dependencies.
- Preserved the encrypted cross-platform transfer protocol, QR pairing, SHA-256 verification, settings, and in-app updates.

## [3.5.13]

- Replaced the Windows WPF desktop client with a WinUI 3 / Windows App SDK interface while retaining the standard Windows title-bar controls.
- Removed the Android browser-based Web Share server, home-screen card, controls, and dedicated tests.
- Preserved direct Android-to-Windows and Windows-to-Android Wi-Fi transfer, QR pairing, encrypted sessions, SHA-256 verification, diagnostics, settings, and in-app updates.
- Split shared transfer, security, preferences, diagnostics, and update logic into the reusable Windows core library.
- Fixed JSON persistence for language, diagnostics, save-folder, update, and paired-device settings, with a regression test for round-trip serialization.

## [3.5.12]

- Added phone-hosted WebShare: a browser-based local transfer page for devices connected to the phone's Wi-Fi hotspot, allowing uploads to the phone and downloads from it without a Windows client or internet connection.
- Added a temporary authenticated QR/link for browser access, upload progress, safe file naming, and explicit server start/stop controls.
- Preserved the existing app-to-app Wi-Fi transfer flow.

## [3.5.11]

- Fixed Android Keystore AES-GCM pairing persistence by allowing the Keystore to generate the encryption IV, resolving Huawei EMUI 12 `Caller-provided IV not permitted` failures.
- Select the Android local IPv4 interface by matching the Windows QR target subnet before binding the pairing socket, avoiding accidental binding to an unrelated network interface.

## [3.5.10]

- Changed Android group joining to open the QR scanner directly without opening Wi-Fi settings or shutting down an active phone hotspot.
- Preserved an app-managed local-only hotspot when switching to QR joining.
- Bound outbound QR pairing to the phone's active local Wi-Fi/hotspot IPv4 address when available and added connection diagnostics.

## [3.5.9]

- Fixed QR re-pairing so a fresh invitation secret replaces a stale saved pairing key on both Android and Windows.
- Added an explicit authenticated pairing-request identity while keeping the existing transfer identity format compatible.
- Stopped requesting Android LocalOnlyHotspot automatically at app startup; hotspot hosting now starts only after the user chooses Create group.
- Improved discovery diagnostics and suppressed expected socket-close noise during receiver shutdown.

## [3.5.8]

- Restored visible Windows caption controls for minimize, maximize/restore, and close, with standard resize and drag behavior.
- Reworked the Windows group invitation layout so the QR stays fully visible on laptop displays; increased QR resolution and added a display-size decode regression test.
- Added dedicated C/C++ and Python source-file filters to the Windows send picker while keeping the all-files option.

## [3.5.7]

- Removed the Windows encrypted-record writer's stack allocation analyzer warning without changing the wire format.
- Updated the Windows installer architecture declaration to support x64-compatible Windows systems, including ARM64 Windows 11 emulation.
- Refreshed the CI and release actions to the supported Node.js 24 runtime line.


Release notes are maintained per version. The release workflow reads the section matching the exact value in the root `VERSION` file. Add a new `## [x.y.z]` section before preparing each release.

## [3.5.6]

- Accelerated Windows installer downloads with up to four parallel HTTP byte ranges when supported by the download host, while retaining sequential fallback and SHA-256 verification.


## [3.5.5]

- Prevented a false "Group ready" state when either the Windows TCP transfer listener or UDP discovery socket cannot start; both sockets now start atomically and partial startup is cleaned up.
- Replaced the hard-coded 192.168.137.x address preference with explicit active Wi-Fi gateway selection; ambiguous multiple Wi-Fi routes now ask the user to keep only the phone hotspot connected.
- Centralized Windows QR rendering and added automated checks for the generated high-resolution PNG, invitation parsing, socket-start rollback, and address selection.
- Added shared protocol conformance vectors exercised by both Kotlin and C# tests for QR invitation, device discovery, peer identity, and authenticated pairing proofs.

## [3.5.4]

- Removed the legacy Bluetooth transport implementation, controls, Android permissions, Windows dependency, and obsolete Bluetooth settings; existing transport preferences are normalized to Wi-Fi.
- Fixed the Windows group invitation QR layout with a larger dedicated panel, high-resolution rendering, and the required quiet zone to prevent clipping.
- Simplified group creation, joining, and connection status text in Persian and English while preserving encrypted pairing and two-way file transfer.

## [3.5.3]

- Increase the Windows in-app updater's reusable download and file buffers from 1 MiB to 5 MiB, with regression tests for the configured buffer size.

## [3.5.2]

- Export diagnostic logs from Android and Windows as a single UTF-8 `.txt` report containing application metadata and retained log files.
- Align the Wi-Fi protocol and security documentation with QR-based remembered pairing, paired-session authentication, and the unpaired eight-digit verification flow.
- Clarify Android local-only hotspot startup requirements and the manual system-settings fallback.
- Generate stable GitHub Release notes from this exact changelog section so the in-app updaters display the changes belonging to the released version.
