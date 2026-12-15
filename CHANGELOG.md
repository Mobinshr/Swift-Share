# Changelog

Release notes are maintained per version. The release workflow reads the section matching the exact value in the root `VERSION` file. Add a new `## [x.y.z]` section before preparing each release.

## [3.5.3]

- Removed the legacy transport implementation, interface controls, permissions, and Windows dependency; Wi-Fi QR pairing is the only supported connection path.
- Hardened Wi-Fi-only settings migration and updated the interface and protocol documentation to match QR-based pairing and encrypted sessions.
- Increased the Windows in-app updater's reusable download and file buffers from 1 MiB to 5 MiB, with a matching regression test.

## [3.5.2]

- Export diagnostic logs from Android and Windows as a single UTF-8 `.txt` report containing application metadata and retained log files.
- Align the Wi-Fi protocol and security documentation with QR-based remembered pairing, paired-session authentication, and the unpaired eight-digit verification flow.
- Clarify Android local-only hotspot startup requirements and the manual system-settings fallback.
- Generate stable GitHub Release notes from this exact changelog section so the in-app updaters display the changes belonging to the released version.
