# Swift Share transport security

## Implemented Wi-Fi protection

Every Wi-Fi TCP connection begins with a mandatory secure handshake before the file header is sent or accepted. There is no plaintext fallback.

1. The peers exchange fresh ephemeral ECDH public keys on NIST P-256 and independent random nonces.
2. Both derive the ECDH shared secret and use HKDF-SHA-256 to derive separate client-to-server and server-to-client AES-256-GCM keys and nonce prefixes.
3. Each direction uses monotonically increasing record counters, unique 96-bit GCM nonces, and the counter as authenticated additional data. Records are limited to 64 KiB of plaintext.
4. The file frame (filename, size, SHA-256 and payload) is transported only inside the encrypted record stream. SHA-256 remains an end-to-end file-integrity check; AES-GCM provides transport confidentiality and record integrity.
5. For remembered devices, the handshake is authenticated using the pairing secret established during QR pairing, combined with the fresh session material. Android stores its pairing data using Android Keystore-backed encryption. For a device that is not paired, the clients can present an eight-digit short authentication string for users to compare on both devices.

Paired connections therefore do not require a fresh manual code comparison for every file. The receiving app still asks the user to approve each incoming file connection.

## Security properties and limitations

- The handshake rejects malformed or unsupported handshakes and does not fall back to plaintext protocol v2.
- Fresh ephemeral ECDH material provides a new session secret for each connection; the stored pairing secret authenticates the peer relationship.
- Manual short-code comparison is only meaningful when users compare the values shown by both intended devices and cancel on a mismatch.
- The implementation uses standard platform cryptographic primitives (P-256 ECDH, HKDF-SHA-256 and AES-256-GCM) but is a custom application protocol, not TLS. It has not undergone an independent security audit.
- Pairing-secret lifecycle, revocation behavior, rate limiting, platform keystore/storage behavior, and resistance to implementation-level race conditions require dedicated testing and review.
- Bluetooth Classic requests authenticated and encrypted links from the operating-system Bluetooth stack; this is separate from the Wi-Fi session protocol.

Do not describe this implementation as formally audited or as providing a guarantee against every attack. Users should only pair with devices they trust and should keep both devices and their operating systems updated.

## Required validation

Before relying on this mode for sensitive files, perform Android 10+ to Windows 10/11 interoperability testing on real adapters and test:
- QR pairing, paired reconnect, removal/revocation, and pairing-store reset;
- manual short-code matching and mismatch for unpaired peers;
- legacy/plaintext peers and unsupported handshake versions;
- interrupted or malformed handshakes and truncated/tampered encrypted records;
- replay, sequence reuse, altered record authentication tags, and wrong pairing secrets;
- cancellation while either side is showing a verification prompt;
- disconnects during large transfers and recovery of temporary files.

CI unit tests and Windows startup smoke tests do not replace real Android-device, hotspot, adapter, and cross-platform transfer testing.
