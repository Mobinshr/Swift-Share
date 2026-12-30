# Swift Share security status

> **Classification: unencrypted local-network transport.** The stable application must not be presented as providing confidential or authenticated Wi-Fi transfers.

## Current transport mode (v4.1.0+)

**Wi-Fi traffic is not encrypted.** The encrypted session was removed from Android and Windows during compatibility diagnosis and has not been restored. The current clients send the protocol directly over raw TCP.

The following network protections are not active:

- P-256 ECDH key exchange
- HKDF-SHA-256 session-key derivation
- HMAC pairing-key proofs
- AES-256-GCM authenticated-encryption records
- Cryptographic authentication of a remembered peer

Peer identity, command bytes, filenames, file sizes, file contents, and acknowledgements are sent directly over the TCP connection. A device with access to the hotspot may capture the traffic, read transferred files, impersonate a remembered device ID, or modify the stream.

**Do not use Swift Share's current Wi-Fi transport for sensitive files or private messages.** Use only a private hotspot that you control, with no untrusted devices connected. Public/shared Wi-Fi is not suitable. A private hotspot reduces exposure to unrelated networks; it does not add encryption or cryptographic authentication.

## What remains enabled

- The receiver still asks for approval for each incoming file. This is a user-consent step, not cryptographic peer authentication.
- SHA-256 is still used to detect accidental file corruption and changes between preparation and sending. Since the digest is sent on the same unencrypted connection, it does not defend against an active attacker who can modify both digest and payload.
- Pairing records and invitation tokens are stored as plain text in Android app preferences and the Windows user profile. Anyone with local access to those settings/files can read them.
- The app still restricts discovery and transfer sockets to the selected Wi-Fi interface and subnet. Network-interface binding is not encryption or authentication.
- The v4.1.1+ TCP Ping/Pong fallback checks an expected remembered device ID in plaintext on the selected subnet. It is not a cryptographic challenge and does not authenticate the peer.

Neither the network stream nor the locally stored pairing records are encrypted in v4.1.0.

## Compatibility

The plaintext transport in v4.1.0 is not wire-compatible with v4.0.9 and earlier. Both devices must run v4.1.0 or newer. Previous encrypted pairing records are discarded; scan a fresh QR invitation on both devices.

## Release and validation policy

Do not describe the current transport as secure, encrypted, or authenticated. UI approval prompts, QR pairing, subnet restrictions, and SHA-256 integrity checks do not change that classification.

CI unit tests, Android emulator integration tests, and Windows installer smoke tests do not replace testing with a real Android 10+ device, the target Windows adapter, and the actual phone hotspot. Validate first-time QR pairing, reconnect, both transfer directions, large files, interrupted transfers, approval/decline, and device/network changes before normal use.
