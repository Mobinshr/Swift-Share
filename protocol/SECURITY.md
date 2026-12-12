# Swift Share transport security plan

## Current release boundary

Protocol v2 verifies that the received file matches its advertised SHA-256 digest and asks the receiver to approve each incoming request. These controls do not encrypt Wi-Fi traffic and do not authenticate the Wi-Fi sender. Use Wi-Fi only on a trusted private LAN; do not send sensitive data over guest, public, or otherwise untrusted networks.

Bluetooth Classic requests link authentication/encryption from the operating-system Bluetooth stack. This does not substitute for testing the full transfer path on each supported adapter and driver.

## Required design for a secure Wi-Fi protocol revision

A future protocol revision must not silently treat an untrusted peer as trusted. The implementation should include:

1. A one-time pairing flow that persists a cryptographic identity for each trusted device.
2. An authenticated key exchange (for example, TLS 1.3 with pinned peer public keys/certificates), with a human-verifiable short authentication string when first pairing.
3. Mutual peer verification before the sender transmits filenames, sizes, or file contents.
4. Explicit protocol-version negotiation and downgrade rejection; secure peers must not silently fall back to plaintext.
5. Tests for invalid certificates/keys, changed identities, replayed pairing data, mismatched authentication strings, interrupted handshakes, and protocol-version mismatch.
6. Cross-platform interoperability tests between Android 10+ and Windows 10/11 before enabling the secure mode by default.

## Release gate

Until that design is implemented and independently exercised on real devices, the Wi-Fi security warning in the apps and README must remain visible. Do not describe protocol v2 as encrypted or authenticated.
