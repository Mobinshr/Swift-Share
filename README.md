# Swift Share

Direct file transfer between Android and Windows over Bluetooth or a shared local Wi-Fi network.

> **Current development target:** v3.0.0

## Platforms

- **Android:** Kotlin, Android 10 (API 29) and newer.
- **Windows:** C# / WPF, x64. Distributed as a per-user Setup installer only; no separate .NET runtime or administrator rights are required.
- **Transports:** Bluetooth Classic RFCOMM and local-network TCP with automatic UDP device discovery.
- **Integrity:** SHA-256 is checked while receiving; a file is finalized only after its digest matches.
- **Updates:** Both apps use the latest stable GitHub Release metadata, select the exact versioned platform package, and verify its SHA-256 digest before installation.
- **Android interface:** Refreshed Material 3 dark interface with a clear Wi-Fi/Bluetooth selector, focused device lists, distinct send/receive actions, and reorganized settings.

## Wi-Fi transfer

Wi-Fi transfer works locally. Internet access is not required, but both devices must be connected to the same Wi-Fi/LAN and the receiving app must have Wi-Fi receiving enabled.

1. Connect the phone and PC to the same private Wi-Fi network.
2. On the receiving device, open Swift Share and select **Start Wi-Fi receiving**.
3. On the sending device, select **Search for devices**.
4. Select the destination device, choose a file, and send it.
5. The receiving device asks for approval before it accepts the file.

The apps discover receivers with UDP broadcast on port **43820** and transfer file data over TCP port **43821**. Received files are saved in `Downloads/Swift Share`.

On Windows, allow Swift Share through Windows Defender Firewall on **Private networks** when prompted. Guest networks, client/AP isolation, VPN routing, or firewall rules may prevent discovery or connection. If automatic discovery does not work, first check that both devices are on the same local network and that ports 43820/UDP and 43821/TCP are not blocked.

### Wi-Fi security (protocol v3)

Wi-Fi file traffic is protected by **mutual TLS 1.2** using ECDHE-RSA/AES-GCM. Each installation creates a persistent RSA-2048 device identity (Android Keystore on Android; the current-user certificate store on Windows). The peer certificate fingerprint is pinned to the device identity after first pairing.

On first contact, both devices display the same eight-digit security code. Compare the code on both screens and accept on both devices only when it matches. If it does not match, reject the connection. The app does not send filenames, file sizes, or file contents until both devices have accepted the pairing and the secure protocol-v3 marker has been exchanged.

Subsequent connections require the saved certificate fingerprint. A changed certificate for an already-known device identity is rejected; no automatic replacement or plaintext fallback is allowed. UDP discovery (port 43820) remains an unauthenticated local broadcast and can reveal that Swift Share is present on the network; discovery names are not used as authenticated identities. Bluetooth Classic continues to use authenticated/encrypted Bluetooth connections.

## Bluetooth transfer

1. Pair the phone and PC in their operating-system Bluetooth settings.
2. Enable Bluetooth receiving on the destination device.
3. Approve the incoming request.
4. Select the paired device on the sender, choose a file, and send it.

Bluetooth uses Classic RFCOMM (not Bluetooth LE). Android only accepts paired Bluetooth devices. Windows outgoing connections request Bluetooth authentication and encryption.

## Transfer integrity and reliability

- The shared version-2 file frame includes the filename, file size, SHA-256 digest, and payload.
- Sender and receiver validate the complete payload; the receiver only finalizes the file after the digest matches.
- Partial files are removed after interruption or integrity failure.
- Filenames are sanitized; sender-provided paths are never used as destination paths.
- The receiver checks available disk space before writing.
- The sender waits for an acknowledgement after the destination has committed the verified file.
- Each connection transfers one file. Multi-file selections are queued sequentially as separate connections; the receiving device approves each file independently. Background receiving is not included.

## Settings and interface

- **Android:** Material 3 dark interface with Wi-Fi/Bluetooth selection, nearby-device discovery, separate send/receive actions, Persian and English, and update management in Settings.
- **Windows:** WPF interface aligned with the Android home-screen layout, with Wi-Fi/Bluetooth selection, separate send/receive actions, Persian and English, and update management in Settings.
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

- Pull requests run Android unit tests/build and Windows protocol tests/build. Pull requests never publish releases.
- Every push to `main` runs both platforms' tests and build jobs.
- After both platform jobs pass, the workflow reads the version from the root `VERSION` file, creates the matching `vX.Y.Z` tag automatically, builds and verifies the permanently signed Android APK, and publishes exactly two files: the Windows Setup installer and the signed Android APK. No separate JSON update manifest is created.
- If that version has already been released with all required assets, the workflow skips publishing instead of creating a duplicate release.
- If a tag was created but publishing did not finish, rerunning the same successful main workflow can reuse that tag and complete the missing release assets.
- To prepare the next release, update only the root `VERSION` file to the next semantic version and merge the change to `main`. Do not create tags manually.

Starting with v1.0.0, releases are published as standard stable GitHub Releases after the automated Android and Windows test/build jobs pass.

## Current development target v3.0.0

- Android Bluetooth now requests the required runtime scan permission and performs an active nearby-device inquiry.
- Android shows unpaired nearby devices as visible but not sendable until the user pairs them in system settings.
- Windows uses the native Bluetooth inquiry API to request current unknown-device discovery results; bonded devices are kept in a dedicated collapsed list and remain sendable.
- Wi-Fi requires mutual TLS 1.2, RSA-2048 device certificates, pinned peer identities, first-pair eight-digit code comparison, and the strict protocol-v3 marker. No plaintext fallback is permitted.
- Multi-file selection is available over both Wi-Fi and Bluetooth. Every selected file is sent as an independent transfer with a separate receiver approval and SHA-256 acknowledgement.
- An active outgoing transfer can be cancelled on either platform. Cancellation closes the active connection and stops the rest of the selected-file queue; receiver-side incomplete temporary files are cleaned up. A file already committed by the receiver just before cancellation may remain saved.
- Physical phone-to-PC transfer tests are still required before calling Bluetooth discovery and file transfer hardware-verified.

## Compatibility

- Android minimum version: Android 10 (API 29).
- Windows recommended package: per-user Setup installer (self-contained, no separate .NET runtime, no administrator rights required).
- Bluetooth requires a supported Bluetooth adapter and driver on Windows.
- Wi-Fi requires both devices to be on the same reachable local network.
- Secure Wi-Fi requires v3.0.0 or newer on both devices. Older Wi-Fi clients are rejected without a plaintext fallback.
- Wi-Fi discovery v3: UDP 43820. Secure Wi-Fi file transfer: TCP 43821.
- Bluetooth protocol v2 is compatible with v0.2.0 and newer. Wi-Fi transfer and discovery are included starting with v0.3.0.

## License

See the repository's MIT `LICENSE` file.
