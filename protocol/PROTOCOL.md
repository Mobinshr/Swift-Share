# Swift Share Transfer Protocol

Protocol version 2 defines the file frame shared by Bluetooth Classic and local Wi-Fi transports. Each connection carries one file. When the user selects multiple files, the sender opens one connection per file and sends the queue sequentially; the receiver approves each connection independently.

## Transports

- **Bluetooth Classic:** RFCOMM using service UUID `A2B4C6D8-E0F1-4A23-9B5C-7D8E9F001122`. Android only accepts paired devices; Windows outgoing connections request authentication and encryption.
- **Wi-Fi/LAN:** TCP on port `43821`. Both devices must be reachable on the same local network. Automatic receiver discovery uses UDP broadcast on port `43820` with the discovery messages implemented by `WifiTransport`.

The Wi-Fi TCP stream is not end-to-end encrypted by this protocol. User approval and SHA-256 integrity checks do not authenticate the sender or provide confidentiality. Use Wi-Fi mode only on a trusted private network. Do not send sensitive files over public or untrusted Wi-Fi. Authenticated Wi-Fi encryption is a protocol-v3 requirement; it must include an explicit device-pairing/trust step and must not silently fall back to plaintext.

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

Protocol v2 deliberately does not claim Wi-Fi confidentiality or peer authentication. A secure Wi-Fi revision must negotiate a mutually authenticated encrypted session after a one-time device trust step (for example, certificate/public-key pinning with a short authentication-string comparison). It must verify peer identity before file metadata or payload is sent, reject downgrade attempts, and fail closed when authentication fails. Merely wrapping TCP in TLS while accepting every certificate, or relying on SHA-256 file integrity, is not sufficient.

## Compatibility

Protocol v2 is not wire-compatible with v1. Both devices must run Swift Share v0.2.0 or newer for Bluetooth transfer. Wi-Fi discovery and transfer are included starting with Swift Share v0.3.0.
