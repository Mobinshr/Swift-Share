# Swift Share Transfer Protocol

Protocol version 2 defines the file frame shared by Bluetooth Classic and Wi-Fi transports. Each connection carries one file. When multiple files are selected, the sender processes them sequentially, opening one connection per file; the receiver approves each incoming file independently.

## Transports

- **Bluetooth Classic:** RFCOMM using service UUID `A2B4C6D8-E0F1-4A23-9B5C-7D8E9F001122`. Android accepts paired Bluetooth devices; Windows outgoing connections request authentication and encryption from the operating system.
- **Wi-Fi Direct-style local hotspot:** TCP on port `43821`. Android starts a local-only hotspot; Windows joins that hotspot. A shared home/office router and internet access are not required. Automatic receiver discovery uses UDP on port `43820` while the devices are on the same hotspot network.

## Wi-Fi session establishment and pairing

Before the protocol-v2 file frame is exchanged, both peers establish a mandatory encrypted session. The peers exchange fresh ephemeral P-256 ECDH public keys and random nonces. HKDF-SHA-256 derives separate directional AES-256-GCM keys and nonce prefixes. Application data is sent as ordered authenticated records (up to 64 KiB of plaintext per record), with monotonically increasing counters authenticated as additional data. There is no plaintext fallback.

The QR invitation is used to introduce the devices and establish a remembered pairing. It carries the connection invitation and pairing material needed by the peer; users should only scan a QR code displayed by the intended Swift Share device. The pairing secret is stored locally by the applications (Android protects its pairing store with Android Keystore-backed encryption). On later connections, the peers authenticate the handshake using the stored pairing secret together with the fresh ECDH session material.

When a device is not paired, the session can use an eight-digit short authentication string for manual comparison. Users must compare the displayed values on both devices and cancel if they differ. A successfully paired connection does not require repeating the manual code comparison for every file.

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

The sender computes SHA-256 before sending and checks the source again while streaming. The receiver computes SHA-256 while writing. It only publishes/moves the completed file when the digest matches the header. A corrupt, incomplete, or changed file is removed.

After the verified file has been committed to storage, the receiver sends one byte: `0x06`. The sender waits for this acknowledgement before reporting success. The acknowledgement means the payload length and SHA-256 digest were verified and the destination committed the file.

## Consent rules

- The receiving app asks the user to approve every incoming file connection.
- Bluetooth receivers only accept paired devices.
- Wi-Fi receiving is intended for the private hotspot/session established by Swift Share; users should only pair with devices they trust.
- One file per connection. Multiple files are queued sequentially. No cloud relay or background receiving is provided by this protocol.

## Security limitations

The cryptographic handshake and pairing behavior are implemented by the Android and Windows clients. The protocol is custom and has not undergone independent cryptographic review. Pairing material is sensitive: do not share invitation QR codes or diagnostic exports that might contain private operational information. Revoke/remove a remembered device in the app if it should no longer be trusted.

## Compatibility

Protocol v2 is not wire-compatible with v1. Both devices must run Swift Share v3.0.0 or newer for the secure Wi-Fi session. Bluetooth file transfer remains compatible with prior protocol-v2 versions.
