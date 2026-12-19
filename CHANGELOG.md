# Changelog

## [4.1.0]

- Remove the P-256 ECDH, HKDF-SHA-256, pairing-key HMAC, and AES-256-GCM record layer from Android and Windows Wi-Fi sessions. Both apps now exchange peer identity, commands, file headers, and file payloads directly over plaintext TCP for connection diagnosis. QR pairing UI, local pairing-store protection, per-file receiver approval, and SHA-256 accidental-corruption checks remain; plaintext network traffic is visible and modifiable by devices with access to the hotspot. Do not send sensitive files and use only a private hotspot.

## [4.0.9]

- Add a connected-device share conversation on Android and Windows. Each successfully received file appears as a message with its name, sender, received time, size, and a clear image/video/audio/document/archive/file category; selecting a message opens the received file with the device's default app. Keep the latest 40 received items for the current app session without changing the encrypted transfer protocol or per-file approval.

