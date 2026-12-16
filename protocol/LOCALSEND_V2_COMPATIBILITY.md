# LocalSend Protocol v2.2 compatibility

Swift Share is implementing native LocalSend v2.2 interoperability on the feature branch. The existing Swift Share transport remains available for already-paired devices. This work does not change `main` or the stable release.

Official specification: https://github.com/localsend/protocol

## Implemented on this branch

- LocalSend v2.2 device-information DTOs, JSON serialization and validation on Android and Windows.
- Persistent RSA-2048 self-signed device certificates and SHA-256 certificate fingerprints.
- UDP multicast announce/listen on `224.0.0.167:53317`, including HTTP registration probes and certificate fingerprint pinning for HTTPS peers.
- HTTPS receive servers on both platforms using TCP port `53317`.
- `POST /api/localsend/v2/register` and `GET /api/localsend/v2/info`.
- `POST /api/localsend/v2/prepare-upload` with explicit user approval, per-file upload tokens and session/IP binding.
- `POST /api/localsend/v2/upload` with streaming writes, safe destination names, content-length validation and optional SHA-256 verification.
- `POST /api/localsend/v2/cancel`.
- Outgoing LocalSend transfer clients on Android and Windows, including prepare/upload requests, HTTPS certificate pinning, progress reporting and cancellation.
- Nearby LocalSend devices appear in the existing device list. The QR-based Swift Share pairing and its private transport remain available for backward compatibility.

## Network contract

| Purpose | Contract |
|---|---|
| Multicast discovery | UDP `224.0.0.167:53317` |
| HTTP server | TCP `53317` by default |
| Announcement | Device information with `announce: true` sent by UDP |
| Registration | `POST /api/localsend/v2/register` |
| Upload preparation | `POST /api/localsend/v2/prepare-upload` |
| File upload | `POST /api/localsend/v2/upload?sessionId=...&fileId=...&token=...` |
| Cancel | `POST /api/localsend/v2/cancel?sessionId=...` |
| Debug info | `GET /api/localsend/v2/info` |

LocalSend's native upload design needs only one peer to host the HTTP API server for a transfer. Swift Share currently starts that server on both platforms so either side can send or receive.

## Security controls

- HTTPS peers are authenticated by validating the presented self-signed certificate and matching its SHA-256 fingerprint to the fingerprint from discovery. The JSON fingerprint is not used as a substitute for TLS certificate validation.
- The API does not require mutual TLS client certificates; the LocalSend v2.2 protocol uses the receiver's TLS certificate identity and the sender pins that identity.
- Incoming transfers require explicit approval in the app. Each file is associated with an unguessable token, a session and the sender's IP address.
- Filenames are treated as leaf names; file size and content length are bounded; file bodies are streamed rather than loaded into memory.
- When a SHA-256 checksum is supplied, the receiver verifies it before making the file visible.
- Diagnostics do not include transfer payloads or pairing secrets.

## Not yet verified / not implemented

- Physical interoperability with the official LocalSend Android and Windows clients has not yet been tested. CI build and unit-test success alone do not prove cross-application compatibility.
- The reverse-transfer browser API (`prepare-download` / `download`) is not implemented; Swift Share advertises `download: false`.
- Subnet scanning fallback for networks that block multicast is not implemented yet.
- Session expiry, long-running transfer interruption/retry and multi-file parallel transfer behavior still need dedicated interoperability tests.

## Verification sequence

Before merging or publishing this feature, test at least:
1. Swift Share Android sends to LocalSend Android.
2. LocalSend Android sends to Swift Share Android.
3. Swift Share Windows sends to LocalSend Android and Windows.
4. LocalSend Windows sends to Swift Share Windows and Android.
5. Large-file integrity, rejection, cancellation, reconnect and duplicate-filename behavior.

Keep this pull request in draft until those interoperability checks pass. The current CI validates source compilation, unit tests, Windows installer startup and Android debug APK generation; it does not perform physical LocalSend interoperability tests.
