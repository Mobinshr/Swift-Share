# Swift Share hardware validation

The automated test suite covers protocol logic, filename handling, network selection policies, QR generation, application startup, and Windows installer upgrades. Android emulator instrumentation additionally checks the MediaStore receive/commit path. These checks do **not** prove that an OEM hotspot, physical Wi-Fi adapter, or Android-to-Windows transfer works on real hardware.

## Current validation status

No completed physical-device validation record is currently committed in this repository. Therefore, a green GitHub Actions run must not be described as hardware validation. The required matrix below remains outstanding until dated results are recorded.

Use this checklist before describing a release as hardware-validated.

## Required Android-to-Windows matrix

| Test device | OS | Required checks |
|---|---|---|
| Huawei Y8p (AQM-LX1) | Android 10 / EMUI 12 | Local-only hotspot, manual hotspot fallback, QR pairing, paired reconnect, send and receive |
| At least one non-Huawei Android device | Android 12 or newer | Nearby Wi-Fi permission, hotspot setup, QR pairing, send and receive |
| Windows laptop with Wi-Fi | Windows 10 22H2 | Join phone hotspot, display and scan invitation, send and receive |
| Windows laptop with Wi-Fi | Windows 11 | Join phone hotspot, display and scan invitation, send and receive |

## Transfer and recovery checks

- Send one small file in each direction and verify the destination bytes against the source SHA-256.
- Send a zero-byte file, a large file (at least 1 GiB), a Persian filename, an emoji filename, and a filename near the 255-byte UTF-8 limit.
- Select several files, interrupt a later file, and confirm only unacknowledged files remain in the queue.
- Cancel an incoming request and confirm no destination file is committed.
- Disconnect Wi-Fi during a transfer, reconnect to the phone hotspot, and verify that the application requires an explicit rediscovery/restart where appropriate.
- Stop and restart the phone hotspot and verify stale sockets are closed and the new address is selected.
- Test insufficient destination space and verify no partial file is left behind.
- Test paired reconnect and QR re-pair after the saved peer key is stale or no longer matches.


- From Windows, initiate an incoming file transfer while the Android app is showing the Conversation page and while Settings is open. In both cases, the Android approval dialog must appear above the current screen; accept the request and verify the file and SHA-256 acknowledgement complete.

## Record each run

Add one row per physical-device combination after completing the checks. Do not mark a row successful based only on emulator or CI results.

| Date (UTC) | App version | Device / Wi-Fi adapter | OS build | Hotspot type | Direction and file cases | Result | Diagnostic reference |
|---|---|---|---|---|---|---|---|
| — | — | — | — | — | — | Not yet recorded | — |

Record the app version, device model, Android/Windows build, Wi-Fi adapter, hotspot type (automatic local-only or manual), file size, direction, result, and diagnostic log. Redact invitation payloads and pairing material before sharing logs.

A release is hardware-validated only after the required physical-device tests pass. A successful GitHub Actions run alone must not be reported as a hardware test.
