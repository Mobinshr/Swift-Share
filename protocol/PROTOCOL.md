# Swift Share Transfer Protocol

Protocol version 2 defines the file frame used by the Wi-Fi transport. Each connection carries one file. When multiple files are selected, the sender opens one connection per file and sends the queue sequentially; the receiver approves each incoming file independently.

## Transports

- **Wi-Fi direct hotspot:** The Android phone creates a local-only hotspot and the Windows laptop joins it. The transfer does not require a separate home/office router, shared LAN, or internet access. Automatic discovery uses UDP broadcast on port `43820`; file transfers use TCP on port `43821`.

The Android app selects one unambiguous local Wi-Fi IPv4 interface before starting its receive/discovery services. TCP and UDP listeners bind to that address rather than to all device interfaces. The discovery sender and outbound pairing/file-transfer TCP sockets also bind to the same local address. Discovery sends UDP requests only to the broadcast address calculated from that interface's subnet mask. Windows applies the same rule: its TCP listener, UDP discovery responder/sender, and outbound pairing/file-transfer sockets are restricted to the selected phone-hotspot Wi-Fi interface and its directed subnet broadcast. Neither platform uses global `255.255.255.255` discovery or scans unrelated adapters. If UDP does not reveal a saved peer, v4.1.1+ may probe that peer's last known IP over TCP port `43821`, but only after verifying that it belongs to the selected Wi-Fi subnet. Android monitors the selected address while its receiver is active; a changed or temporarily missing hotspot address closes stale sockets and restarts the listeners when a unique Wi-Fi address returns. Its UDP discovery socket is independently recreated after transient I/O errors while monitoring remains active. Windows debounces address-change notifications for 2.5 seconds, preserves a route that recovers during that interval, and attempts a controlled rebind if the original route remains unavailable. If multiple candidate Wi-Fi interfaces cannot be distinguished safely, Android stops discovery instead of guessing. The app does not request a second local-only hotspot automatically; it requests a local-only hotspot only after the user explicitly chooses Create group. The Android local-only hotspot API can be unavailable or rejected by some device or OS configurations. During group creation, the Android app requests the required Wi-Fi permission and, on Android 10–12, may require Location Services to be enabled. If automatic hotspot startup fails, the app opens the system hotspot settings as a manual fallback and resumes group setup when the user returns with the hotspot active.

## Wi-Fi session and pairing (v4.1.0+)

The encrypted session layer has been removed. After TCP connects, the client sends the peer-identity line (`SWIFT-SHARE-PEER/1` for transfer or `SWIFT-SHARE-PEER/2` with `PAIR` for pairing). Both sides then exchange command bytes and, for transfers, the file frame directly on the raw TCP stream.

There is no P-256 ECDH exchange, HKDF derivation, HMAC peer proof, AES-GCM record framing, network confidentiality, or cryptographic authentication of the remote device. The QR invitation still carries pairing information and the apps remember paired device IDs locally, but these application-level checks are not a secure network identity proof. A device with access to the hotspot may spoof a remembered device ID or inspect/modify traffic.

Pairing records and their invitation tokens are also stored as plain text in Android app preferences and the Windows user profile. Existing encrypted pairing records from v4.0.9 are not read by this diagnostic version; both devices must be paired again with a fresh QR invitation.

The receiving app still asks the user to approve every incoming file. This is a consent step, not cryptographic authentication.

Starting with v4.1.1, the connection command set also includes a paired-device liveness probe. The client sends command byte `0x04` after its peer-identity line. A receiver answers only when that identity belongs to a locally remembered peer, sending command byte `0x05` followed by its 32-byte ASCII device ID. The client compares that value with the expected saved peer ID. This is a plaintext reachability check only; it is not cryptographic authentication and must not be treated as a security boundary. TCP sockets also enable keep-alive and TCP_NODELAY. These options improve socket behavior but do not encrypt or authenticate the connection.

## Text chat messages (v4.2.0+)

A paired device may open a separate TCP connection and send command byte 0x06 after the peer-identity line. The command is followed by a four-byte big-endian UTF-8 payload length and the message bytes. Payloads must contain 1–8192 bytes and valid, non-empty UTF-8 text. The receiver replies with one byte, 0x07, after the complete message has been read and accepted into the in-memory conversation. A sender adds the message to its own conversation only after receiving this acknowledgement. Each message uses one TCP connection; no cloud relay or additional listening port is used.

Text messages and file traffic use the existing plaintext TCP session. The chat frame is not encrypted or cryptographically authenticated. Use only a private hotspot that you control, and do not send sensitive messages or files. Chat history is held locally for the current app session.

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
- Wi-Fi pairing should only be performed with a device the user intends to trust; QR invitations contain pairing material.
- One file per connection. Multiple files are queued sequentially. No cloud relay is provided.
- On Android, an active receiver uses a connected-device foreground service with Wi-Fi and partial wake locks to reduce sleep-related interruptions while the app UI is backgrounded. Android can still stop the hotspot or terminate the app; the service cannot guarantee uninterrupted operation after process death or force-stop.

## Compatibility

Protocol v2 is not wire-compatible with v1. Both devices must run v4.1.0 or newer for the plaintext Wi-Fi session.
