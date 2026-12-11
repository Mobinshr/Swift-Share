# Swift Share

Fast, verified Bluetooth Classic file transfer between Android and Windows.

> **Status:** Preview release — v0.2.0

Swift Share is a two-platform file transfer project:
- **Android:** Kotlin, Android 10 (API 29) and newer.
- **Windows:** C# / WPF, x64.
- **Transport:** Bluetooth Classic RFCOMM with a versioned transfer protocol.
- **Integrity:** SHA-256 verification before a received file is committed.
- **Updates:** In-app update check and verified installer download on both platforms.

## Transfer workflow

1. Pair the phone and PC in their operating-system Bluetooth settings.
2. Open Swift Share on the receiving device and enable receiving.
3. Approve the incoming connection on the receiving device.
4. Select the paired device on the sender and choose a file.

Received files are saved in `Downloads/Swift Share`. Keep the receiving app open while waiting for a file. Each transfer uses one RFCOMM connection.

## Security and reliability

- Android uses a secure RFCOMM socket and rejects connections from devices that are not paired.
- The receiver asks the user to approve every incoming connection.
- Windows outgoing connections require Bluetooth authentication and encryption.
- The sender and receiver both calculate SHA-256. The receiver only finalizes the file if the digest matches.
- Partial files are removed after interruption or integrity failure.
- The receiver checks available storage before writing.
- Stopping receive mode closes the listening socket and any active connection.
- The Android sender stages a selected URI into a temporary file once, so content providers that cannot be reopened are supported.

Bluetooth pairing is the device trust boundary. Only pair devices you trust; unpair a device to revoke access.

## In-app updates

Both apps check GitHub Releases for `swift-share-update.json`, download the platform installer, and verify the published SHA-256 digest before installation.

- **Android:** The user confirms the package installation through Android's system installer. Android may require enabling "Install unknown apps" for Swift Share.
- **Windows:** The downloaded EXE is verified first. A helper process waits for Swift Share to close, replaces the running executable, keeps a rollback copy during startup, and launches the updated app.
- **Performance:** Transfer progress is published to the interface at most about 8 times per second on both platforms, instead of dispatching a UI update for every 64 KB block. File transfer and SHA-256 verification continue for every block.
- **Both platforms:** Installer downloads stop after 15 minutes total or 3 minutes without receiving data. Interrupted partial files are removed, and the in-app retry starts a fresh verified download.

Updates are available only for releases that include the update manifest asset.

## Android signing setup

The release workflow uses one repository Actions secret named `MOBIN_APPS_SIGNING_BUNDLE`, matching the shared signing-bundle setup used by the other Mobin Apps projects. Put the complete private signing-bundle text in that one secret; do not create four separate secrets.

Never commit the keystore or its passwords to this public repository, put them in release assets, or print them in workflow logs. Keep a secure offline backup of the signing bundle.

**Important migration note:** v0.1.0 was a preview APK signed with a temporary debug key. It cannot be upgraded in place to the permanent release key. The first permanent-signed release requires uninstalling v0.1.0 once before installing the new APK. After that one-time migration, future releases signed with the same keystore can update in place.

## Builds, tests, and automatic releases

- Pull requests run Android unit tests/build and Windows protocol tests/build. Pull requests never publish releases.
- Every push to `main` runs both platforms' tests and build jobs.
- After both platform jobs pass, the workflow reads the version from the root `VERSION` file, creates the matching `vX.Y.Z` tag automatically, builds and verifies the permanently signed Android APK, and publishes the Windows x64 executable plus the Android APK and `swift-share-update.json` manifest.
- If that version has already been released with all required assets, the workflow skips publishing instead of creating a duplicate release.
- If a tag was created but publishing did not finish, rerunning the same successful main workflow can reuse that tag and complete the missing release assets.
- To prepare the next release, update only the root `VERSION` file to the next semantic version (for example, `0.2.1`) and merge the change to `main`. Do not create tags manually.

Releases are published as GitHub prereleases until the app has completed real-device compatibility testing.

## Compatibility notes

- Android minimum version: Android 10 (API 29).
- Windows package: self-contained x64 executable. Windows Bluetooth adapter and driver support are required.
- Both devices must run protocol v2 (Swift Share v0.2.0+) to transfer files.
- Wi-Fi transfer, background receiving, and multi-file queues are not included.

## License

See the repository's MIT `LICENSE` file.
