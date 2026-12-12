# Swift Share Transfer Protocol

Protocol version 2 defines the file frame shared by Bluetooth Classic and local Wi-Fi transports. Each connection carries one file. When the user selects multiple files, the sender opens one connection per file and sends the queue sequentially; the receiver approves each connection independently.

## Transports

- **Bluetooth Classic:** RFCOMM using service UUID `A2B4C6D8-E0F1-4A23-9B5C-7D8E9F001122`. Android only accepts paired devices; Windows outgoing connections request authentication and encryption.
- **Wi-Fi/LAN:** TCP on port `43821`. Both devices must be reachable on the same local network. Automatic receiver discovery uses UDP broadcast on port `43820` with the discovery messages implemented by `WifiTransport`.

Wi-Fi uses a mandatory secure session handshake before the file frame. The peers exchange ephemeral P-256 ECDH public keys and 32-byte nonces, derive directional AES-256-GCM keys using HKDF-SHA-256, and protect the TCP stream as ordered authenticated records. Both apps display an eight-digit short authentication string derived from the session secret. Users must compare all eight digits on both devices before proceeding; otherwise they must cancel. There is no plaintext fallback. The verification is per connection, so each file in a multi-file queue requires a new comparison. The protocol is a custom application-level construction, not TLS, and has not received an independent security audit.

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

- The receiving app asks the user to approve every incoming connection before accepting the file.
- Bluetooth receivers only accept paired devices.
- Wi-Fi receivers should only be enabled on a trusted private LAN.
- One file per connection. No cloud relay or background receiving.

## Security roadmap

Wi-Fi secure-session revision 1 is mandatory before the protocol-v2 file frame. Its handshake is described above. The eight-digit code comparison is the human authentication step; if the code is not compared or does not match, users must reject the transfer. The app rejects old plaintext peers and never downgrades. Persistent public-key pinning and remembered device trust are future improvements.

## Compatibility

Protocol v2 is not wire-compatible with v1. Both devices must run Swift Share v2.11.0 or newer for the secure Wi-Fi session. Bluetooth file transfer remains compatible with prior protocol-v2 versions.
