# Swift Share

Fast and simple Bluetooth Classic file transfer between Android and Windows.

> **Status:** Early development — v0.1.0

Swift Share is a two-platform file transfer project:
- **Android:** Kotlin, Android 10 (API 29) and newer.
- **Windows:** C# / WPF, Windows 10 and newer.
- **Transport:** Bluetooth Classic RFCOMM with one shared, versioned transfer protocol.
- **Builds:** GitHub Actions builds an installable Android debug APK and a self-contained Windows x64 executable.

## Current development scope

The first milestone focuses on reliable one-file transfers in both directions. Devices must first be paired using the Android or Windows Bluetooth settings. Keep the receiving Swift Share app open while waiting for an incoming file.

Wi-Fi transfer, automatic pairing, background receiving, multi-file queues, and release signing are not part of this first milestone.

## Repository layout

- `android/` — Android application.
- `windows/` — Windows desktop application.
- `protocol/` — shared wire-protocol specification.
- `.github/workflows/` — automated builds.

## Build outputs

Pushes and pull requests trigger CI builds. The workflow uploads:
- an Android debug APK (suitable for installation and testing; its debug signing key is not a permanent release key);
- a self-contained Windows x64 application.

A stable Android release signature must be configured using protected GitHub Actions secrets before publishing update-compatible public releases. Never commit a keystore or private signing key.

## Bluetooth notes

Swift Share uses Bluetooth Classic RFCOMM (not Bluetooth Low Energy). Both devices need Bluetooth Classic support and must be paired before connecting. Actual throughput depends on the Bluetooth adapters, drivers, signal conditions, and device power management.

## Security

Only accept transfers from devices you trust. Incoming file names are sanitized and the declared file size is checked before writing. Transfers are sent directly over the Bluetooth connection; no cloud relay is used.

## License

The project license will be added before the first public release.
