# Swift Share Transfer Protocol

Protocol version 2 uses one authenticated Bluetooth Classic RFCOMM connection per file. Both apps use this service UUID:

`A2B4C6D8-E0F1-4A23-9B5C-7D8E9F001122`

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

The receiver validates the header before creating the destination. It sanitizes the filename, ignores sender-supplied paths, checks available disk space and writes to a pending/temporary destination.

## Integrity and acknowledgement

The sender computes SHA-256 before sending and checks the source again while streaming. The receiver computes SHA-256 while writing. It only publishes/moves the completed file when the digest matches the header. A corrupt, incomplete, or changed file is removed.

After the verified file has been committed to storage, the receiver sends one byte: `0x06`. The sender must wait for this acknowledgement before reporting success. The acknowledgement therefore means both the byte count and SHA-256 digest were verified.

## Connection and consent rules

- Transport: Bluetooth Classic RFCOMM, not Bluetooth LE.
- Android creates a secure RFCOMM service socket and only accepts paired devices.
- Windows requires authenticated and encrypted Bluetooth connections for outgoing transfers.
- The receiving app asks the user to approve every incoming connection before accepting its file.
- Pairing is performed in the operating-system Bluetooth settings. Unpair a device to revoke its trusted status.
- One file per connection. No cloud relay or Wi-Fi fallback.

## Compatibility

Protocol v2 is not wire-compatible with v1. Both devices must run Swift Share v0.2.0 or newer before transferring files.