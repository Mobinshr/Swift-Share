# Swift Share Transfer Protocol

Protocol version 2 defines the file frame shared by Bluetooth Classic and Wi-Fi transports. Each connection carries one file. When multiple files are selected, the sender opens one connection per file and sends the queue sequentially; the receiver approves each incoming file independently.

## Transports

- **Bluetooth Classic:** RFCOMM using service UUID `A2B4C6D8-E0F1-4A23-9B5C-7D8E9F001122`. Android accepts paired Bluetooth devices; Windows outgoing connections request authentication and encryption from the operating system.
- **Wi-Fi direct hotspot:** The Android phone creates a local-only hotspot and the Windows laptop joins it. The transfer does not require a separate home/office router, shared LAN, or internet access. Automatic discovery uses UDP broadcast on port `43820`; file transfers use TCP on port `43821`.

The Android local-only hotspot API can be unavailable or rejected by some device or OS configurations. During group creation, the Android app requests the required Wi-Fi permission and, on Android 10–12, may require Location Services to be enabled. If automatic hotspot startup fails, the app opens the system hotspot settings as a manual fallback and resumes group setup when the user returns with the hotspot active. This fallback is platform-dependent and must be validated on real devices.

## Wi-Fi session establishment and remembered pairing

Before a file frame is exchanged, both peers establish a mandatory encrypted session. The peers exchange fresh ephemeral P-256 ECDH public keys and random nonces. HKDF-SHA-256 derives separate directional AES-256-GCM keys and nonce prefixes. Application data is carried as ordered authenticated records (up to 64 KiB of plaintext per record), with monotonically increasing counters authenticated as additional data. There is no plaintext fallback.

The QR invitation is used to establish a remembered peer relationship. It contains connection information and a 256-bit pairing secret; it must only be scanned by the intended Swift Share device and should be treated as sensitive. The apps store the pairing secret locally: Android protects the pairing store with Android Keystore-backed AES-GCM encryption, while Windows protects it with current-user DPAPI.

For a remembered peer, the handshake authenticates both sides using the stored pairing secret together with fresh ephemeral ECDH session material. A successful paired connection does not require a repeated eight-digit code comparison. For an unpaired peer, the apps expose an eight-digit short authentication string; users must compare all digits on both devices and cancel if they differ. The receiving app still asks the user to approve every incoming file.

This is a custom application-level protocol, not TLS, and it has not received an independent security audit.

## Frame layout

All integer fields are big-endian. Text is UTF-8.

| Field | Size | Description |
|---|---:|---|
| Magic | 4 bytes | ASCII `SWFT` |
| Version | 4 bytes | Integer `2` |
| File size | 8 bytes | Raw payload length; 0 through 100 GiB |
| Name length | 4 bytes | UTF-8 filename byte count; 1–255 |
| Filename | variable | UTF-8 filename only, never a path |
| SHA-256 | 32 bytes | Digest of the complete payload |
| Payload | File size | Exact file bytes |

The receiver validates the header before creating the destination. It sanitizes the filename, ignores sender-supplied paths, checks available disk space, and writes to a pending/temporary destination.

## Integrity and acknowledgement

The sender computes SHA-256 before sending and checks the source again while streaming. The receiver computes SHA-256 while writing. It only publishes the completed file when the digest matches the header. A corrupt, incomplete, or changed file is removed.

After the verified file has been committed to storage, the receiver sends one byte: `0x06`. The sender waits for this acknowledgement before reporting success. The acknowledgement means the payload length and SHA-256 digest were verified and the destination committed the file.

## Consent and limitations

- The receiving app asks the user to approve every incoming file.
- Bluetooth receivers only accept paired devices.
- Wi-Fi pairing should only be performed with a device the user intends to trust; QR invitations contain pairing material.
- One file per connection. Multiple files are queued sequentially. No cloud relay or background receiving is provided.

## Compatibility

Protocol v2 is not wire-compatible with v1. Both devices must run Swift Share v3.0.0 or newer for the secure Wi-Fi session. Bluetooth file transfer remains compatible with prior protocol-v2 versions.
