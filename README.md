# Swift Share

Direct file transfer between Android and Windows over a phone-hosted local Wi-Fi hotspot.

> **Security notice:** The current Wi-Fi transport is unencrypted and does not cryptographically authenticate the remote device. Use only a private hotspot that you control, and do not send confidential or sensitive files or messages.

This page describes the project and stays version-independent. Release-specific changes and downloads are listed on the GitHub Releases page.


## Platforms

- **Android:** Kotlin, Android 10 (API 29) and newer.
- **Windows:** C# / WinUI 3 with Windows App SDK, x64. Distributed as one self-contained per-user Setup installer; no separate .NET or Windows App SDK installation and no administrator rights are required.
- **Transport:** Direct TCP file transfer over the Android phone's local Wi-Fi hotspot. The current transport provides neither in-transit encryption nor cryptographic peer authentication.
- **Integrity:** SHA-256 is checked while receiving; a file is finalized only after its digest matches.
- **Updates:** Both apps use the latest stable GitHub Release metadata, select the exact versioned platform package, and verify its SHA-256 digest before installation.
- **Android interface:** Refreshed Material 3 dark interface focused on Wi-Fi group pairing, file transfer, and reorganized settings.
- **Browser transfer:** The phone-hosted Web Share server and browser transfer page have been removed; transfers now use the native Android and Windows apps.

## Wi-Fi transfer

Wi-Fi transfer now works only through a **direct hotspot created by the Android phone**. The phone is the hotspot; the Windows laptop joins that hotspot. The apps no longer use the old shared-router/shared-LAN connection method. No home router, office Wi-Fi, or internet access is required.

For tighter network isolation, Android first uses the Wi-Fi interfaces reported by the platform connectivity service, then keeps a conservative OEM SoftAP interface-name fallback for local-only hotspot implementations that are not exposed as a regular Network. It selects one unambiguous Wi-Fi IPv4 interface and starts its TCP/UDP receiver only after the hotspot address is available. The Android discovery sender and outbound pairing/transfer sockets are also bound to that address; discovery sends only to that interface's subnet broadcast. If Android cannot identify one unambiguous interface or cannot start both receiver sockets, it fails closed; when automatic local-only hotspot startup does not produce a usable interface, Swift Share closes that reservation and offers the system hotspot settings as a manual fallback.

Windows does not start transfer listeners or discovery when the app opens. It starts them only after you explicitly choose **Create group**, **Join group**, or **Search again**, and binds them to the one active Wi-Fi IPv4 route selected by Windows. Windows can identify the wireless adapter and route, but cannot independently prove that its SSID is the phone hotspot; connect to the phone hotspot first and disconnect other Wi-Fi networks. When Windows reports a network-address change, Swift Share checks whether the exact Wi-Fi adapter and local address used by the session are still available. Notifications from unrelated VPN, Ethernet, or secondary adapters do not interrupt a healthy session. A lost route receives a 2.5-second grace period; if it remains unavailable, Swift Share attempts a controlled rebind on the selected Wi-Fi route. If that recovery fails, choose **Search again** after reconnecting to the phone hotspot.

1. Open Swift Share on Android and choose **Create group**. Grant the nearby Wi-Fi permission when requested. The app then starts a local-only hotspot and shows its network name and password. On Android 10–12, Location Services may need to be enabled because Android requires it for this hotspot API; Swift Share does not read GPS coordinates. If the automatic hotspot starts but Android does not expose a usable network interface to the app, the app closes that reservation and opens Android's hotspot settings; enable the regular hotspot there and return to Swift Share.
2. On Windows, connect the laptop's Wi-Fi to the hotspot name and password shown on the phone. The laptop must use Wi-Fi; Ethernet is not used for Wi-Fi transfers.
3. After the laptop is connected to the phone hotspot, open Swift Share on Windows and choose **Create group** to display its QR invitation. On Android, choose **Join group** and scan that QR code once to pair the devices. Windows services remain closed until this explicit action. Transient route changes are recovered automatically when possible; use **Search again** if recovery cannot complete.
4. After pairing, the apps automatically discover the trusted device over this direct hotspot. Either side can choose files and send them; the receiving side asks for approval.
5. Keep the laptop connected to the phone's hotspot during transfers. There is no separate Wi-Fi receiving mode. After reopening Swift Share, choose **Search again** (or create/join the group again) to explicitly restart Windows discovery and receiving. The Android receiver can continue while its foreground transfer service and hotspot remain active.

Within the phone-created hotspot, the apps use UDP discovery on port **43820** and TCP transfers on port **43821**. UDP remains restricted to the selected Wi-Fi subnet; if UDP does not reveal a remembered peer, the apps can try a short TCP Ping/Pong probe at that peer's last known IP on the same subnet. Received files are saved in `Downloads/Swift Share`.

On Windows, allow Swift Share through Windows Defender Firewall on **Private networks** when prompted. VPN routing or firewall rules can still block the direct connection. If pairing or discovery fails, confirm that Windows is connected to the phone's hotspot (not another Wi-Fi network) and that ports 43820/UDP and 43821/TCP are not blocked. If Windows has multiple Wi-Fi networks connected, disconnect the others and leave only the phone hotspot active so the QR invitation uses the correct route.

### Wi-Fi transport status

The current release line uses raw TCP for compatibility diagnosis. The former encrypted session layer has not been restored. Wi-Fi peer identity, commands, filenames, file sizes, payload bytes, and acknowledgements travel over ordinary TCP without network encryption or cryptographic peer authentication.

This means:

- Anyone with access to the same hotspot or able to monitor its traffic may read filenames and file contents.
- A device on the hotspot may impersonate a remembered device ID or alter traffic. QR pairing and the approval dialog are not cryptographic network authentication.
- SHA-256 remains as a file-corruption/source-change check, but because its digest travels in the same untrusted connection, it does not protect against a malicious network attacker.
- Pairing records and their invitation tokens are also stored as plain text in Android app preferences and the Windows user profile. Anyone with local access to those files/settings may read them.

Pairing records are not encrypted at rest either. Existing v4.0.9 encrypted pairing records are discarded; pair both devices again by scanning a fresh QR code. Use only a private hotspot that you control, transfer non-sensitive files, and do not use this version on public/shared Wi-Fi. The plaintext transport is not wire-compatible with v4.0.9 or earlier; both devices must use v4.1.0 or newer. The TCP Ping/Pong fallback added in v4.1.1 only checks for the expected remembered device ID in plaintext; it does not add cryptographic authentication or change these security limitations.

## Transfer integrity and reliability

- The shared version-2 file frame includes the filename, file size, SHA-256 digest, and payload. Wi-Fi carries this frame directly over the unencrypted TCP stream.
- Sender and receiver validate the complete payload; the receiver only finalizes the file after the digest matches.
- Partial files are removed after interruption or integrity failure.
- Filenames are sanitized; sender-provided paths are never used as destination paths.
- The receiver checks available disk space before writing.
- The sender waits for an acknowledgement after the destination has committed the verified file.
- Each connection transfers one file. Multi-file selections are queued sequentially as separate connections; the receiving device approves each file independently.
- **Android background receiving:** While an active Wi-Fi receiver is running, a connected-device foreground service owns the local-only hotspot reservation, holds a Wi-Fi lock, and renews a one-hour partial wake lock every 50 minutes. This helps the receiver continue while the app UI is backgrounded or the screen is off. Android may still stop the hotspot or terminate the process; this is not a guarantee of persistence after force-stop, process death, or system hotspot shutdown.

## Settings and interface

- **Android:** Material 3 dark interface with phone-hosted hotspot setup, QR-based paired-device discovery, one send action with automatic Wi-Fi receiving, Persian and English, and update management in Settings.
- **Windows:** Fluent WinUI 3 interface with a native Windows title bar, direct phone-hotspot Wi-Fi, QR-based paired-device discovery, one send action with automatic Wi-Fi receiving, Persian and English, and update management in Settings.
- **Share conversation:** After connection, each successfully received file appears in a chat-style timeline with its filename, sender, time, size, and media/document category. Select a message to open the received file with the device's default app. The latest 40 items are kept for the current app session.
- **Multi-file sending:** Select multiple files in one picker on either platform. Swift Share sends them sequentially as separate transfers; each file is independently hashed and acknowledged, and the receiving device asks for approval for each incoming file. The sender can cancel the current transfer and stop the remaining queue; an incoming partial file is discarded. If the receiver had already committed the current file at the moment of cancellation, it may still be present.
- Wi-Fi is the only supported transport. Both apps keep dedicated settings.

## In-app updates

Both apps follow the same Qandil-style update contract. They check for stable updates every six hours, read the exact version and package filenames from the GitHub Release description, present installed/new version details and only the release's `## Changes` section, then wait for the user to choose Download and Install. Download progress is shown while the GitHub-published SHA-256 digest is verified before installation. A user can defer an update without downloading it. The next release also records the last check time so the six-hour interval is respected across app restarts.

- **Android:** The user confirms package installation through Android's system installer. Android may require enabling "Install unknown apps" for Swift Share.
- **Windows installed edition:** The downloaded Setup installer is SHA-256 verified, then a separate helper waits for the app to close and runs a silent per-user update. The installer updates `%LOCALAPPDATA%\\Programs\\Swift Share`; a previous executable is kept for rollback and diagnostics are written to `%LOCALAPPDATA%\\Swift Share\\update.log`.
- **Windows:** The only Windows package in new releases is the versioned per-user Setup installer. Windows updates verify that exact Setup asset, then run it silently while retaining rollback protection.
- **No separate update manifest:** Releases contain only the versioned Android APK and Windows Setup installer. Both apps read the exact platform filename from the GitHub Release description and verify the file using the SHA-256 digest supplied by GitHub.
- **One-time upgrade from v1.0.2 and earlier:** Those already-published app builds still expect the old JSON manifest and cannot discover this manifest-free release through their in-app updater. Install v2.7.0 manually once; subsequent updates use the direct GitHub Release method.
- **Release integrity:** Both platforms require a GitHub-published SHA-256 digest. Draft and prerelease releases are ignored.
- **Performance:** Transfer progress is throttled to reduce UI-thread overhead while hashing and file transfer continue for every block.
- **Both platforms:** Installer downloads stop after 15 minutes total or 3 minutes without receiving data. Interrupted partial downloads are removed before retry.

## Android signing setup

The release workflow uses one repository Actions secret named `MOBIN_APPS_SIGNING_BUNDLE`, matching the shared signing-bundle setup used by the other Mobin Apps projects. Put the complete private signing-bundle text in that one secret; do not create four separate secrets.

Never commit the keystore or its passwords to this public repository, put them in release assets, or print them in workflow logs. Keep a secure offline backup of the signing bundle.

**Important migration note:** v0.1.0 was a preview APK signed with a temporary debug key. It cannot be upgraded in place to the permanent release key. The first permanent-signed release requires uninstalling v0.1.0 once before installing the new APK. After that one-time migration, future releases signed with the same keystore can update in place.

## Builds, tests, and automatic releases

- Pull requests validate the exact `VERSION` section in `CHANGELOG.md`, then run Android unit tests/build and Windows protocol tests/build. Pull requests never publish releases.
- Every push to `main` runs both platforms' tests and build jobs.
- After both platform jobs pass, the workflow reads the version from the root `VERSION` file, creates the matching `vX.Y.Z` tag automatically, generates release notes from the matching `CHANGELOG.md` section, builds and verifies the permanently signed Android APK, and publishes exactly two files: the Windows Setup installer and the signed Android APK. No separate JSON update manifest is created.
- If that version has already been released with all required assets, the workflow skips publishing instead of creating a duplicate release.
- If a tag was created but publishing did not finish, rerunning the same successful main workflow can reuse that tag and complete the missing release assets.
- To prepare the next release, update only the root `VERSION` file to the next semantic version and merge the change to `main`. Do not create tags manually.

Starting with v1.0.0, releases are published as standard stable GitHub Releases after the automated Android and Windows test/build jobs pass.

## Hardware validation

GitHub Actions success confirms automated builds, unit tests, emulator checks, and installer smoke tests only. It does not establish compatibility with a physical OEM hotspot, phone, or laptop Wi-Fi adapter. See [the hardware-validation matrix](protocol/HARDWARE-VALIDATION.md); do not describe a release as hardware-validated until a dated physical-device record is added there.

## Compatibility

- Android minimum version: Android 10 (API 29).
- Windows minimum version: Windows 10 version 1809 (build 17763) or newer.
- Windows recommended package: self-contained WinUI 3 per-user Setup installer (includes the Windows App SDK runtime files; no administrator rights required).
- Wi-Fi requires the Windows laptop to join the local-only hotspot created by the Android phone; no shared router or internet is needed.
- Wi-Fi discovery: UDP 43820. Wi-Fi file transfer: TCP 43821.
- Wi-Fi transfer and discovery are included starting with v0.3.0.

## License

See the repository's MIT `LICENSE` file.
