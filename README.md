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

Updates are available only for releases that include the update manifest asset.

## Android signing setup (required for update-compatible releases)

The workflow builds debug APKs for CI. Tag-based release builds require a permanent Android keystore; never commit it to this public repository.

Create a keystore once and keep a secure backup. For example, on a computer with Java installed:

```powershell
keytool -genkeypair -v -keystore swift-share-release.jks -alias swiftshare -keyalg RSA -keysize 4096 -validity 10000
```

Convert the keystore to one Base64 line (PowerShell):

```powershell
[Convert]::ToBase64String([IO.File]::ReadAllBytes("swift-share-release.jks"))
```

In GitHub, open **Settings → Secrets and variables → Actions** and add these repository secrets:

- `ANDROID_KEYSTORE_BASE64`: the Base64 output above.
- `ANDROID_KEYSTORE_PASSWORD`: the keystore password.
- `ANDROID_KEY_ALIAS`: `swiftshare` (or the alias you chose).
- `ANDROID_KEY_PASSWORD`: the key password.

The same keystore and passwords must be used for every future Android release. Do not send them in chat, commit them, or put them in workflow logs.

**Important migration note:** v0.1.0 was a preview APK signed with a temporary debug key. It cannot be upgraded in place to the permanent release key. The first permanent-signed release requires uninstalling v0.1.0 once before installing the new APK. After that one-time migration, future releases signed with this same keystore can update in place.

## Builds, tests, and releases

- Pull requests run Android unit tests/build and Windows protocol tests/build.
- Pushes to `main` run both platform builds.
- Creating a tag such as `v0.2.0` starts release builds. The Android release job deliberately fails unless all four signing secrets are configured.
- The release workflow uploads the Android APK, Windows x64 EXE, and update manifest with SHA-256 hashes.

## Compatibility notes

- Android minimum version: Android 10 (API 29).
- Windows package: self-contained x64 executable. Windows Bluetooth adapter and driver support are required.
- Both devices must run protocol v2 (Swift Share v0.2.0+) to transfer files.
- Wi-Fi transfer, background receiving, and multi-file queues are not included.

## License

See the repository's MIT `LICENSE` file.
