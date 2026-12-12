# Swift Share transport security

## Wi-Fi protocol v3

Wi-Fi file transfer is carried only inside a mutually authenticated TLS 1.2 session. The required cipher baseline is ECDHE-RSA/AES-GCM. Windows 10 and Android 10 are supported by this TLS 1.2 baseline; the implementation does not require TLS 1.3.

Each installation creates a persistent RSA-2048 self-signed device certificate. Android keeps its private key in Android Keystore. Windows stores its certificate and private key in the current user's Personal certificate store. The certificate subject contains a stable random device ID. Peers pin the SHA-256 certificate fingerprint to that device ID.

On first contact, both sides exchange trust state inside TLS, then show the same eight-digit code derived from the sorted pair of certificate fingerprints. The user must compare the code on both devices and accept on both sides. A mismatch or rejection closes the session. Filenames, sizes, file contents, and file-transfer frames are not sent until both peers accept and exchange the exact `SWIFT-SHARE-WIFI/3` application protocol marker inside TLS.

For subsequent sessions, the saved fingerprint must match the certificate presented for that device ID. If an already paired identity changes, the connection fails closed; the app does not automatically replace the pin or downgrade to plaintext. The user must explicitly remove the old pairing before trusting a replacement identity.

The file frame remains the existing version-2 frame inside the authenticated TLS channel. Bluetooth Classic remains on its existing authenticated/encrypted operating-system transport and RFCOMM file frame.

## Discovery boundary

UDP discovery v3 continues on port 43820 to locate local peers. Discovery broadcasts are not authenticated and can reveal that Swift Share is present on the local network. The advertised name/address are only display/discovery hints; they are never treated as a cryptographic identity and cannot authorize a transfer. The TLS certificate and the first-pair code establish identity before file metadata or payload is exchanged.

## Release gate

- Both Android and Windows unit/build jobs must pass.
- Windows packaged installer startup and installation smoke tests must pass in Persian and English.
- Negative tests cover invalid/weak identities, changed pins, mismatched pairing codes, rejected pairing, interrupted sessions, and protocol-marker mismatch.
- Physical phone-to-PC TLS handshake, first pairing, repeat pairing, cancellation, and transfer checks are still required before describing device interoperability as hardware-verified.
