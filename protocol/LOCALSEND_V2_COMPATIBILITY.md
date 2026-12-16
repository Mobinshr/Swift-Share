# LocalSend Protocol v2.2 compatibility plan

Swift Share is moving from its private SWIFT-SHARE protocol to the public LocalSend REST protocol. The existing protocol remains in the source history while the replacement is developed and tested; this branch does not change the stable release.

## Compatibility target

Implement the LocalSend Protocol v2.2 wire format on Android and Windows. The protocol's device-information version field is a protocol version such as 2.2; the API route is /api/localsend/v2/....

Official specification: https://github.com/localsend/protocol

## Network contract

| Purpose | Contract |
|---|---|
| Multicast discovery | UDP 224.0.0.167:53317 |
| HTTP server | TCP port 53317 by default |
| Announcement | Discovery information with announce: true sent by UDP |
| Registration | POST /api/localsend/v2/register |
| Upload preparation | POST /api/localsend/v2/prepare-upload |
| File upload | POST /api/localsend/v2/upload?sessionId=...&fileId=...&token=... |
| Cancel | POST /api/localsend/v2/cancel?sessionId=... |
| Reverse transfer preparation | POST /api/localsend/v2/prepare-download |
| Reverse transfer download | GET /api/localsend/v2/download?sessionId=...&fileId=... |
| Debug info | GET /api/localsend/v2/info |

The first functional milestone is bidirectional device discovery and authenticated file sending/receiving between Swift Share and LocalSend clients. The reverse-transfer browser API is an additional capability and is not required for native app-to-app compatibility.

## Security requirements

- Support both http and https peers as advertised by discovery.
- For HTTPS, use a persistent per-install self-signed identity and LocalSend-compatible mutual TLS. Pin the discovered peer's SHA-256 certificate fingerprint before sending file metadata or payload.
- Do not trust a fingerprint merely because it appears in the JSON body. On HTTPS, the certificate presented during TLS is the authenticated identity.
- Preserve user approval for incoming files. Validate file IDs, filename leaf names, file sizes, tokens, request IP/session association, and optional SHA-256.
- Stream file bodies to temporary files; do not buffer whole files in memory. Publish only after the full expected byte count and checksum (when supplied) are verified.
- Keep secrets out of diagnostics and never log transfer payloads.

## Delivery sequence

1. **Wire contract and conformance tests** — DTOs, protocol constants, valid/invalid packet tests, and exact JSON field names for Android and Windows. This branch starts here.
2. **Discovery and identity** — persistent TLS identity, UDP multicast announce/listen, registration response handling, duplicate/self filtering, and subnet fallback.
3. **Receive server** — LocalSend v2 register/prepare-upload/upload/cancel endpoints, incoming approval, streaming writes, and integrity checks.
4. **Send client** — peer fingerprint pinning, prepare-upload token exchange, streamed uploads, progress/cancel/error handling.
5. **Application UX** — replace QR pairing as the default flow with a nearby-device list and send/receive actions; retain manual IP entry only as a troubleshooting fallback if needed.
6. **Interoperability verification** — Swift Share Android to LocalSend Android, Swift Share Windows to LocalSend Android, LocalSend Windows to Swift Share Android, and Swift Share Android to Swift Share Windows. Verify both send directions and large-file interruption/retry behavior.

## Current branch status

Only step 1 (the contract foundation) is implemented in this commit. No UI, socket, TLS, or transfer implementation is claimed complete, and no release should be published from this branch yet.
