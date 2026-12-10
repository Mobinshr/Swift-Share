# Swift Share Transfer Protocol

Version 1 uses one Bluetooth Classic RFCOMM connection per file. Both apps use this custom service UUID:

\`A2B4C6D8-E0F1-4A23-9B5C-7D8E9F001122\`

## Frame layout

All integer fields are big-endian. Text is UTF-8.

| Field | Size | Description |
|---|---:|---|
| Magic | 4 bytes | ASCII \`SWFT\` |
| Version | 4 bytes | Integer \`1\` |
| File size | 8 bytes | Raw payload length; 0 through 100 GiB |
| Name length | 4 bytes | UTF-8 filename byte count; 1–255 |
| Filename | variable | UTF-8 filename only, never a path |
| Payload | File size | Exact file bytes |

The receiver sanitizes the filename and chooses its own destination directory. Sender-supplied paths are never used.

## Completion acknowledgement

After writing exactly the declared payload length and flushing it to storage, the receiver sends one byte: \`0x06\`. The sender must wait for this acknowledgement before reporting success.

## Connection rules

- Transport: Bluetooth Classic RFCOMM, not Bluetooth LE.
- Both apps use the same service UUID.
- Device pairing is done in the operating-system Bluetooth settings in v1.
- One file per connection. No cloud relay or Wi-Fi fallback.
