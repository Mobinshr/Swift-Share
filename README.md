# Swift Share

Direct file transfer between Android and Windows over Bluetooth or a shared local Wi-Fi network.

This page describes the project and stays version-independent. Release-specific changes and downloads are listed on the GitHub Releases page.


## Platforms

- **Android:** Kotlin, Android 10 (API 29) and newer.
- **Windows:** C# / WPF, x64. Distributed as a per-user Setup installer only; no separate .NET runtime or administrator rights are required.
- **Transports:** Bluetooth Classic RFCOMM and direct Wi-Fi transfer over a local-only hotspot created by the Android phone.
- **Integrity:** SHA-256 is checked while receiving; a file is finalized only after its digest matches.
- **Updates:** Both apps use the latest stable GitHub Release metadata, select the exact versioned platform package, and verify its SHA-256 digest before installation.
- **Android interface:** Refreshed Material 3 dark interface with a clear Wi-Fi/Bluetooth selector, focused device lists, distinct send/receive actions, and reorganized settings.

## Wi-Fi transfer

Wi-Fi transfer now works only through a **direct hotspot created by the Android phone**. The phone is the hotspot; the Windows laptop joins that hotspot. The apps no longer use the old shared-router/shared-LAN connection method. No home router, office Wi-Fi, or internet access is required.

1. On Android, select **Wi-Fi**. Swift Share starts a local-only hotspot and shows its network name and password. On Android 10–12, Location Services may need to be enabled because Android requires it for this hotspot API; Swift Share does not read GPS coordinates. If the phone rejects automatic local-only hotspot startup, the app opens Android's hotspot settings; turn on the hotspot there and return to Swift Share so it can resume group setup.
2. On Windows, connect the laptop's Wi-Fi to the hotspot name and password shown on the phone. The laptop must use Wi-Fi; Ethernet is not used for Wi-Fi transfers.
3. Open Wi-Fi mode in Swift Share on Windows. Once the laptop is connected to the phone hotspot, the Windows QR invitation appears. Scan it once with the phone to pair.
4. After pairing, the apps automatically discover the trusted device over this direct hotspot. Either side can choose files and send them; the receiving side asks for approval.
5. Keep the laptop connected to the phone's hotspot during transfers. There is no separate Wi-Fi receiving mode and no manual device-search step.

Within the phone-created hotspot, the apps use UDP discovery on port **43820** and TCP transfers on port **43821**. Received files are saved in `Downloads/Swift Share`.

On Windows, allow Swift Share through Windows Defender Firewall on **Private networks** when prompted. VPN routing or firewall rules can still block the direct connection. If pairing or discovery fails, confirm that Windows is connected to the phone's hotspot (not another Wi-Fi network) and that ports 43820/UDP and 43821/TCP are not blocked.

### Wi-Fi security

Wi-Fi transfers establish a fresh encrypted session before any filename or file data is sent. The peers exchange ephemeral P-256 ECDH keys, derive directional AES-256-GCM keys with HKDF-SHA-256, and protect the transfer with authenticated encryption records.

QR pairing establishes a remembered relationship between the two intended devices. The invitation contains pairing material, so scan it only from the Swift Share device you intend to trust and do not share screenshots of it. After pairing, both apps store the 256-bit pairing secret locally (Android protects its pairing store with Android Keystore; Windows uses current-user DPAPI). Subsequent Wi-Fi sessions authenticate the remembered peer using that secret together with fresh ephemeral P-256 ECDH material; the eight-digit comparison is not repeated for an already paired peer.

For a device that is not paired, the apps display an eight-digit short authentication string. Compare all digits on both physical devices and cancel if they differ. The receiving device still asks for approval for every incoming file. Every Wi-Fi session requires the encrypted handshake; malformed, unsupported, or legacy plaintext peers are rejected without a plaintext fallback.

This is a custom application-level protocol, not TLS, and it has not received an independent security audit. Do not treat it as formally audited or as a guarantee against every attack. Bluetooth Classic continues to rely on the operating system's authenticated and encrypted Bluetooth link.

## Bluetooth transfer

1. Pair the phone and PC in their operating-system Bluetooth settings.
2. Enable Bluetooth receiving on the destination device.
3. Approve the incoming request.
4. Select the paired device on the sender, choose a file, and send it.

Bluetooth uses Classic RFCOMM (not Bluetooth LE). Android only accepts paired Bluetooth devices. Windows outgoing connections request Bluetooth authentication and encryption.

## Transfer integrity and reliability

- The shared version-2 file frame includes the filename, file size, SHA-256 digest, and payload. Wi-Fi carries this frame inside the authenticated AES-256-GCM session; Bluetooth continues to use its encrypted RFCOMM connection.
- Sender and receiver validate the complete payload; the receiver only finalizes the file after the digest matches.
- Partial files are removed after interruption or integrity failure.
- Filenames are sanitized; sender-provided paths are never used as destination paths.
- The receiver checks available disk space before writing.
- The sender waits for an acknowledgement after the destination has committed the verified file.
- Each connection transfers one file. Multi-file selections are queued sequentially as separate connections; the receiving device approves each file independently. Background receiving is not included.

## Settings and interface

- **Android:** Material 3 dark interface with Wi-Fi/Bluetooth selection, phone-hosted hotspot setup, automatic paired-device discovery, one send action with automatic Wi-Fi receiving, Persian and English, and update management in Settings.
- **Windows:** WPF interface aligned with the Android home-screen layout, with direct phone-hotspot Wi-Fi, Bluetooth, automatic paired-device discovery, one send action with automatic Wi-Fi receiving, Persian and English, and update management in Settings.
- **Multi-file sending:** Select multiple files in one picker on either platform. Swift Share sends them sequentially as separate transfers; each file is independently hashed and acknowledged, and the receiving device asks for approval for each incoming file. The sender can cancel the current transfer and stop the remaining queue; an incoming partial file is discarded. If the receiver had already committed the current file at the moment of cancellation, it may still be present.
- **Android Bluetooth discovery:** The app actively scans nearby Classic Bluetooth devices. Android 12+ requires the Nearby devices scan permission; Android 10/11 requires location permission and Location Services for scanning. Unpaired devices are visible but cannot be selected for sending until paired in system settings.
- **Windows Bluetooth discovery:** The app uses the Windows Bluetooth API with active inquiry enabled and cached authenticated/remembered-device results disabled. Bonded devices remain selectable in a separate collapsed list.
- Both apps keep a saved preferred transport and dedicated settings.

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

## Compatibility

- Android minimum version: Android 10 (API 29).
- Windows recommended package: per-user Setup installer (self-contained, no separate .NET runtime, no administrator rights required).
- Bluetooth requires a supported Bluetooth adapter and driver on Windows.
- Wi-Fi requires the Windows laptop to join the local-only hotspot created by the Android phone; no shared router or internet is needed.
- Wi-Fi discovery: UDP 43820. Wi-Fi file transfer: TCP 43821.
- Bluetooth protocol v2 is compatible with v0.2.0 and newer. Wi-Fi transfer and discovery are included starting with v0.3.0.

## License

See the repository's MIT `LICENSE` file.
