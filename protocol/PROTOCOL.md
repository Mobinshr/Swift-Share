# Swift Share Transfer Protocol

## Transport layers

Bluetooth Classic uses RFCOMM and its existing authenticated/encrypted operating-system link. Wi-Fi/LAN uses TCP port `43821` and **requires the secure Wi-Fi protocol v3 envelope**. Discovery uses UDP broadcast on port `43820`.

## Wi-Fi secure session v3

1. The client and server perform mutual TLS 1.2 using RSA-2048 self-signed device certificates and an ECDHE-RSA/AES-GCM cipher suite.
2. Each certificate has a stable random device ID in its subject. The remote certificate must be a valid self-signed RSA certificate with a minimum 2048-bit key and SHA-256 signature.
3. The application compares the remote device ID with the locally stored trust record. A changed certificate for a known device ID is rejected.
4. Both sides exchange whether the peer is already trusted. If either side is not trusted, both display the same eight-digit code derived from the sorted SHA-256 fingerprints of the two device certificates. Both users must approve the matching code.
5. The peers exchange the exact application marker `SWIFT-SHARE-WIFI/3` inside TLS. A mismatch, invalid certificate, trust-state mismatch, rejected code, timeout, or unsupported protocol aborts the connection. There is no plaintext fallback.
6. Only after these steps may the sender send the file frame or metadata. The receiver separately asks the user to approve each incoming file.

Android stores its private identity key in Android Keystore. Windows stores its private identity certificate in the current user's Personal certificate store. Peer fingerprint pins are persisted locally on each device.

UDP discovery is not authenticated. It is only a way to find an IP address and display hint. The advertised name is not trusted and cannot be used to authorize a transfer. File names, sizes, contents, and acknowledgements travel only inside the TLS channel.

## File frame inside TLS

The existing version-2 file frame is retained inside the encrypted channel. Each connection carries one file. Multi-file selections use one secure TLS connection per file, sequentially.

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

The receiver validates the header before creating the destination, sanitizes the filename, ignores sender-supplied paths, checks available disk space, and writes to a pending/temporary destination.

## Integrity and acknowledgement

The sender computes SHA-256 before sending and checks the source again while streaming. The receiver computes SHA-256 while writing. It only publishes the completed file when the digest matches. A corrupt, incomplete, or changed file is removed.

After the verified file has been committed to storage, the receiver sends one byte `0x06` over TLS. The sender waits for this acknowledgement before reporting success.

## Consent

- First-time device pairing requires the same eight-digit code to be displayed and accepted on both devices.
- The receiving app separately asks the user to approve every incoming file.
- A previously paired device must present its exact pinned certificate.
- Changed identities, rejected pairing, TLS/cipher mismatch, protocol-marker mismatch, and missing peer certificates fail closed.

## Compatibility

- Wi-Fi v3 requires v3.0.0 or newer on both devices. Older plaintext Wi-Fi clients are rejected.
- Bluetooth continues using its existing RFCOMM file frame and authenticated operating-system link.
- Wi-Fi discovery v3 uses UDP 43820 and secure file data uses TCP 43821.
