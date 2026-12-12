# Swift Share transport security

## Implemented Wi-Fi protection (v2.11.0)

Every Wi-Fi TCP connection begins with a mandatory secure handshake before the file header is sent or accepted. There is no plaintext fallback.

1. The peers exchange fresh ephemeral ECDH public keys on NIST P-256 and independent 32-byte random nonces.
2. Both derive the same shared secret and use HKDF-SHA-256 to derive separate client-to-server and server-to-client AES-256-GCM keys and nonce prefixes.
3. Each direction uses monotonically increasing record counters, unique 96-bit GCM nonces, and the counter as authenticated additional data. Records are limited to 64 KiB of plaintext.
4. Both apps derive an eight-digit short authentication string from the session secret and both nonces. The sender and receiver display that code before file metadata is processed. The users must compare all eight digits and cancel on any mismatch.
5. The regular file frame (filename, size, SHA-256 and payload) is transported only inside the encrypted record stream. SHA-256 remains an end-to-end file-integrity check; AES-GCM provides transport confidentiality and record integrity.

The session is authenticated only when users correctly compare the displayed codes. The current release performs this comparison for every file connection; it does not yet persist or pin long-term Wi-Fi device identities. A multi-file queue therefore requires a fresh code comparison for each file.

## Security properties and limitations

- The handshake rejects malformed or unsupported handshakes and does not fall back to plaintext protocol v2.
- A network intermediary that establishes separate sessions with each endpoint produces different verification codes. Comparing the codes on both physical devices detects that interception.
- If users skip the comparison or approve a mismatched code, peer authentication is not established.
- The implementation uses standard platform cryptographic primitives (P-256 ECDH, HKDF-SHA-256 and AES-256-GCM) but is a custom application protocol, not TLS. It has not undergone an independent security audit.
- Persistent device identities, remembered trust, key rotation/revocation, rate limiting, and formal protocol review remain future work.
- Bluetooth Classic continues to request authenticated and encrypted links from the operating-system Bluetooth stack.

## Required validation

Before relying on this mode for sensitive files, perform Android 10+ to Windows 10/11 interoperability testing on real adapters and test:
- matching and mismatching verification codes;
- a legacy/plaintext peer and unsupported handshake versions;
- interrupted or malformed handshakes and truncated/tampered encrypted records;
- replay, sequence reuse, and altered record authentication tags;
- cancellation while either side is showing its verification prompt.

Until those checks are completed, users should compare both codes carefully and prefer a trusted private LAN.