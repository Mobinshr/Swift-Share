# Swift Share transport security

## Implemented Wi-Fi protection

Every Wi-Fi TCP connection begins with a mandatory secure handshake before the file header is sent or accepted. There is no plaintext fallback.

1. The peers exchange fresh ephemeral ECDH public keys on NIST P-256 and independent random nonces.
2. Both peers authenticate a remembered relationship with a 256-bit pairing secret established during QR pairing. The handshake uses role-bound HMAC proofs so each side verifies the other before the file frame is exchanged.
3. The ECDH shared secret and pairing secret are combined as input key material; HKDF-SHA-256 derives separate client-to-server and server-to-client AES-256-GCM keys and nonce prefixes.
4. Each direction uses monotonically increasing record counters, unique 96-bit GCM nonces, and the counter as authenticated additional data. Records are limited to 64 KiB of plaintext.
5. The regular file frame (filename, size, SHA-256 and payload) is transported only inside the encrypted record stream. SHA-256 remains an end-to-end file-integrity check; AES-GCM provides transport confidentiality and record integrity.

QR pairing establishes the 256-bit secret shared by the two intended devices. A fresh QR scan is an explicit re-pair operation: the peer-identity preface marks it separately from file transfer, and the receiving device authenticates it with the secret from the currently displayed invitation instead of preferring a possibly stale stored key. A successful re-pair replaces the previous local record and rotates the one-time invitation secret. The Android app stores its pairing data in an AES-GCM-encrypted record protected by an Android Keystore key. The Windows app protects its pairing data with DPAPI in the current user's scope.

File transfers require QR pairing first. A remembered peer authenticates using the stored pairing secret together with fresh ephemeral ECDH session material. The receiving app still asks for approval for every incoming file.

## Security properties and limitations

- Malformed or unsupported handshakes are rejected. The apps do not fall back to plaintext file transfer.
- Android first considers interface names exposed by ConnectivityManager networks with TRANSPORT_WIFI, then uses a conservative OEM SoftAP naming fallback for local-only hotspots that Android does not expose as a Network. It still fails closed when the interface is ambiguous and binds sockets only to one selected local IPv4 address; discovery remains restricted to that interface's subnet broadcast. Android monitors hotspot address changes and closes stale listeners before restarting on a detected replacement address. If no usable interface/receiver can be prepared, the app offers the manual system-hotspot fallback.
- Windows binds listeners, discovery sender, and outbound pairing/transfer sockets to one selected Wi-Fi IPv4 route and its subnet broadcast. The Windows client opens no listener or discovery socket at startup: it requires an explicit Create group, Join group, or Search again action. On a network-address event it verifies the exact bound Wi-Fi adapter and address; changes on unrelated VPN/Ethernet/secondary adapters are ignored, while loss of the selected route stops sockets, pending transfers, and invitations. Windows still cannot independently prove the selected SSID is the phone hotspot; the user must ensure it is the phone hotspot before starting a group.
- UDP discovery packets are not encrypted or authenticated. They are restricted to the local hotspot subnet but disclose the Swift Share device name and stable device ID to devices on that subnet. File transfer still requires remembered QR pairing and an authenticated encrypted session.
- Fresh ephemeral ECDH material creates new session keys for each connection; the stored pairing secret authenticates the remembered peer relationship.
- QR invitations contain pairing material. Treat them like credentials: only scan an invitation from the intended device and do not share screenshots or exports containing invitation payloads.
- The implementation uses standard platform cryptographic primitives (P-256 ECDH, HKDF-SHA-256 and AES-256-GCM) but is a custom application protocol, not TLS. It has not undergone an independent security audit.
- This design is not a guarantee against every attack. Key rotation and formal protocol review remain worthwhile future work.

## Required validation

Before relying on Wi-Fi mode for sensitive files, perform Android 10+ to Windows 10/11 interoperability testing on real devices and adapters. Test at least:
- first-time QR pairing, paired reconnect, re-pair after a stale/mismatched stored key, wrong pairing secrets, and pairing-store reset;
- a legacy/plaintext peer and unsupported handshake versions;
- interrupted or malformed handshakes and truncated/tampered encrypted records;
- replay, sequence reuse, and altered record authentication tags;
- cancellation while either side is showing its QR-pairing or incoming-file approval prompt;
- disconnects during large transfers and recovery of temporary files;
- automatic Android local-only hotspot startup and the manual hotspot fallback, including return-from-settings lifecycle behavior.

CI unit tests and Windows installer smoke tests do not replace real Android-device, hotspot, adapter, and cross-platform transfer testing.
