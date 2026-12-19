# Swift Share Transfer Protocol

Protocol version 2 defines the file frame used by the Wi-Fi transport. Each TCP connection carries one file. When multiple files are selected, the sender opens one connection per file and sends the queue sequentially; the receiver approves each incoming file independently.

## Transport

- **Wi-Fi direct hotspot:** The Android phone creates or enables a private hotspot and the Windows laptop joins it. Transfers do not require a separate home/office router or internet access.
- **Discovery:** UDP broadcast on port `43820`.
- **File transfer:** TCP on port `43821`.

The Android app selects one local Wi-Fi IPv4 interface before starting its receive/discovery services. TCP and UDP listeners bind to that address. Windows also binds its listener and discovery sockets to the selected Wi-Fi adapter. Discovery is limited to the selected interface's subnet broadcast; unrelated VPN/Ethernet adapters are not used.

## Plaintext session (v4.1.0+)

The encrypted session layer has been removed. After a TCP connection is established, the client sends the peer-identity line (`SWIFT-SHARE-PEER/1` for transfer or `SWIFT-SHARE-PEER/2` with `PAIR` for pairing). Both sides then exchange command bytes and, for transfers, the file frame directly on the raw TCP stream.

There is no P-256 ECDH exchange, HKDF derivation, HMAC peer proof, AES-GCM record framing, network confidentiality, or cryptographic authentication of the remote device. The QR invitation still carries pairing information and the apps still remember paired device IDs locally, but those UI/trust-list checks are not a secure network identity proof. A device with access to the hotspot may spoof a remembered device ID or inspect/modify traffic.

Android continues to protect its local pairing store using Android Keystore. Windows continues to protect its local pairing store using current-user DPAPI. These protect stored data on each device only; they do not encrypt the network stream.

## File frame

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

The sender computes SHA-256 before sending and checks the source again while streaming. The receiver computes SHA-256 while writing. It publishes the completed file only when the digest matches the header. This detects accidental corruption or source changes; because the digest and payload travel over the same unencrypted TCP stream, it does not protect against a malicious network attacker.

After the verified file has been committed to storage, the receiver sends one byte: `0x06`. The sender waits for this acknowledgement before reporting success.

## Consent and limitations

- The receiver asks the user to approve every incoming file.
- Use only a private hotspot that you control.
- Do not send passwords, personal documents, or other sensitive files over this plaintext transport.
- One file per connection. Multiple files are queued sequentially. No cloud relay or background receiving is provided.

## Compatibility

The plaintext session introduced in v4.1.0 is not wire-compatible with the encrypted session used by v4.0.9 and earlier. Both devices must run v4.1.0 or newer.
