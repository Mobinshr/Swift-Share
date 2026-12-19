# Swift Share

Direct file transfer between Android and Windows over a phone-hosted local Wi-Fi hotspot.

This page describes the project and stays version-independent. Release-specific changes and downloads are listed on the GitHub Releases page.

## Platforms

- **Android:** Kotlin, Android 10 (API 29) and newer.
- **Windows:** C# / WinUI 3 with Windows App SDK, x64. Distributed as one self-contained per-user Setup installer; no separate .NET or Windows App SDK installation and no administrator rights are required.
- **Transport:** Direct TCP file transfer over the Android phone's local Wi-Fi hotspot. The current transport sends network traffic without encryption.
- **Integrity:** SHA-256 is checked while receiving to detect accidental corruption and source changes. It does not provide confidentiality or protect against an active network attacker.
- **Updates:** Both apps use the latest stable GitHub Release metadata, select the exact versioned platform package, and verify its SHA-256 digest before installation.
- **Android interface:** Material 3 dark interface focused on Wi-Fi group pairing, file transfer, and reorganized settings.
- **Browser transfer:** The phone-hosted Web Share server and browser transfer page have been removed; transfers use the native Android and Windows apps.

## Wi-Fi transfer

Wi-Fi transfer works through a **direct hotspot created by the Android phone**. The phone hosts the hotspot and the Windows laptop joins it. The apps do not require a separate home/office router or internet access.

1. Open Swift Share on Android and choose **Create group**. Grant the nearby Wi-Fi permission when requested. The app attempts to start a local-only hotspot and displays its network name and password. On Android 10–12, Location Services may need to be enabled because Android requires it for this hotspot API; Swift Share does not read GPS coordinates. If automatic hotspot startup is unavailable, use the manual hotspot fallback.
2. On Windows, connect the laptop's Wi-Fi to the hotspot shown on the phone.
3. On Windows, choose **Create group** to display its QR invitation. On Android, choose **Join group** and scan the QR code once.
4. After pairing, the apps discover the remembered device. Either side can select files and send them; the receiving side asks for approval.
5. Keep the laptop connected to the phone's hotspot during transfers. After reopening the app or changing networks, search again or recreate/join the group.

Within the phone-created hotspot, discovery uses UDP port **43820** and file transfers use TCP port **43821**. Received files are saved in `Downloads/Swift Share`.

### Plaintext transport warning

Starting with **v4.1.0**, the Wi-Fi session no longer performs P-256 ECDH, HKDF, HMAC peer authentication, or AES-256-GCM record encryption. The peer identity line, commands, filenames, file sizes, file contents, and acknowledgements travel over ordinary TCP without network encryption.

This is an intentional compatibility diagnostic change. It means:

- Anyone with access to the same hotspot or able to monitor its traffic may read filenames and file contents.
- A device on the hotspot may impersonate a remembered device ID or alter traffic. QR pairing and the approval dialog are not cryptographic network authentication.
- SHA-256 remains as a file-corruption/source-change check, but because its digest travels in the same untrusted connection, it is not protection against a malicious network attacker.
- Android still protects its locally saved pairing records with Android Keystore, and Windows still uses current-user DPAPI. That protects local stored data only; it does not encrypt Wi-Fi traffic.

Use only a private hotspot that you control, transfer non-sensitive files, and do not use this version on public/shared Wi-Fi. The new plaintext transport is not wire-compatible with v4.0.9 or earlier; both devices must use v4.1.0 or newer.

## Transfer behavior

- The receiver asks for approval for each incoming file.
- Partial files are removed after interruption or an integrity failure.
- Filenames are sanitized; sender-provided paths are never used as destination paths.
- The receiver checks available disk space before writing.
- The sender waits for an acknowledgement after the destination has committed the received file.
- Each TCP connection transfers one file. Multi-file selections are queued sequentially as separate connections.
- The connected-device conversation shows the latest 40 received items for the current app session, with file name, category, sender, size, and time.

## Updates

Both apps use the same GitHub Release metadata and verify the SHA-256 digest published for each installer before installation.

- Android minimum version: Android 10 (API 29).
- Windows minimum version: Windows 10 version 1809 (build 17763) or newer.

## Development and release

- Android unit tests and APK builds run in GitHub Actions.
- Windows protocol tests, WinUI 3 builds, installer smoke tests, and in-place upgrade checks run in GitHub Actions.
- Pull requests validate the version/changelog and build both platforms. Stable releases are published only after both platform jobs pass.
- The root `VERSION` file is the single source of truth for the next release number.
