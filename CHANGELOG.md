## [Unreleased]

- Add a slim auto-hiding scrollbar to the Windows home page and settings dialog; reveal it on scroll or pointer activity and fade it after 10 seconds of inactivity.

## [4.3.23]

- Add a slim, cyan-accented auto-hiding vertical scrollbar to the Windows home page and settings dialog.
- Keep mouse-wheel scrolling and scrollbar dragging synchronized, and fade the scrollbar after 10 seconds without pointer or scroll activity.


- Split Android and Windows snowfall state/rendering into focused source files, without changing file transfer behavior.

- State the current unencrypted Wi-Fi transport limitation clearly in the README and security documentation.
- Add Android 10 emulator instrumentation for verified MediaStore receives, acknowledgements, and cleanup after digest failure.
- Record that physical-device validation remains outstanding until results are entered in the hardware matrix.
- Audit and automatically prune three stale pre-release branches only when their audited tip SHAs still match.

## [4.3.22]

- Draw the Android waiting Wi-Fi icon once, under the snow layer, removing the doubled red overlay.
- Make the Android Wi-Fi icon blink red like interference as soon as snow gets near it.
- Let snow cling to the Android waiting indicator and the Windows greeting, linger briefly after clearing, then melt.
- Match Windows snowfall density and maximum snowball size to Android.
- Stagger newly added Windows snowflakes when snowfall intensity increases, avoiding a sudden line of flakes at the top.
- Remove a duplicate per-frame Windows snow visual refresh and defer pointer capture until a snow gesture is recognized.

## [4.3.21]

- Fix Windows settings text, options and buttons appearing on the left in Persian (right-to-left) layout.

## [4.3.20]

- Restore the Android waiting-for-connection indicator to the original rounded Wi-Fi icon while preserving progressive snow-triggered red coloring.
- Expand Android and Windows settings with automatic device discovery, transfer-detail visibility, optional auto-open for received files, and low/normal/high snowfall intensity.
- Add Android automatic stable-update checks and paired-device management on both platforms; saved preferences persist across restarts.

## [4.3.19]

- Fix the Android waiting-for-connection Wi-Fi icon being placed off screen in right-to-left layout.
- Move the Android waiting indicator and direct-connection card lower to leave more room for the snow.

## [4.3.18]

- Center the Android direct-connection Wi-Fi/title group and keep the waiting-for-connection indicator centered.
- Turn the three waiting Wi-Fi arcs red progressively as the real snow surface reaches them, with the indicator drawn above the snow layer.

## [4.3.17]

- Let snow fall across the whole screen, with more flakes and size, speed and opacity layers.
- Smooth, shaded snow drift and a short fade-out when a device connects (Android and Windows).
- Snowballs burst when they hit the connection card.
- Clearing the snow now needs a long upward drag and keeps resting snowballs.
- Android snow motion follows elapsed time, so it is the same at 60 and 120 Hz.
- Draw each Windows snowflake as a single Path instead of about 30 elements.

## [4.3.16]

- Fix Windows snowballs disappearing immediately after release: hover snow brushing now removes snowdrift only and never deletes interactive snowballs under the pointer.
- Explicitly settle a newly built Windows snowball onto the snow pile after a gentle release, while preserving flick-to-throw behavior.
- Start Android and Windows snowfall in a staggered stream above the viewport so flakes continuously enter from the top instead of appearing initially throughout the screen.
- Reduce Windows snowflake glyph sizes by about one quarter while preserving their six-armed shape and drift animation.
- Add Android and Windows regression tests for staggered top-edge snowfall spawning.

## [4.3.15]

- Give snowballs a more natural packed-snow surface with irregular grain, tiny highlights, soft compressed streaks, and more dimensional lighting on Android and Windows.
- Add a soft contact shadow and use the same deterministic texture layout on both platforms; keep texture rotating with the snowball's spin.
- Add Android and Windows regression tests ensuring the texture remains inside the ball and avoids a repetitive, evenly spaced pattern.

## [4.3.14]

- Prevent newly formed snowballs from disappearing when the collected snow produces a radius just below the old six-pixel cutoff; any real collected snow is retained as a visible resting ball.
- Preserve partially formed snowballs if a pointer gesture is interrupted or capture is lost.
- Make a gently released or dropped held snowball settle back onto the snow pile instead of being removed in a short-lived particle burst.
- Add Android and Windows regression tests for minimum-visible snowball retention when collected snow is non-zero.


## [4.3.13]

- Replace Windows round snow particles with rotating six-armed branched snowflakes, and center snowfall over the direct-connection card on both platforms.
- Synchronize Android snowfall visibility and cleanup with connection state, matching Windows behavior.
- Improve snowdrift formation with a normalized Gaussian accumulation kernel and interpolated snow-surface depth for smoother contours and contact.
- Use swept landing interpolation for falling flakes and a display-synchronized 60 FPS animation loop on Android, with a matching 60 FPS Windows update timer.
- Track the actual snow removed while rolling a snowball; when a thrown ball hits the connection-card snow line, merge that snow mass into the pile instead of bursting it into particles.
- Add cross-platform regression tests for interpolated surface depth, exact flake landing, and conservation of collected snow mass.

## [4.3.12]

- Make the Android and Windows snowball-building gesture capable of collecting snow and immediately throwing the newly formed ball on the same release flick; keep slow releases resting on the snow pile.
- Make thrown snowballs burst when they land on the actual snow surface at the top of the Direct connection card, instead of passing through it and falling to the bottom of the screen.
- Make left and right throws leave the viewport permanently; an upward throw exits the top edge, briefly disappears, then returns down the mirrored trajectory.
- Add gravity-based upward launch correction, air resistance, spin, and a shaded, textured snowball appearance on both platforms.
- Center the Android Direct connection heading while keeping the waiting-for-connection status centered below it.
- Add regression tests for card-top impact interpolation, horizontal exits, and top-exit return velocity on Android and Windows.

## [4.3.11]

- Fix the Windows Settings dialog's Persian right-to-left layout by sizing its content to the available viewport, stretching labels and controls across the full width, and aligning combo-box values and options to the selected language direction.
- Hide the vertical scrollbar in Windows Settings while keeping mouse-wheel and keyboard scrolling enabled.
- Keep the save-folder field and diagnostic log panel responsive to the available dialog width.

## [4.3.10]

- Remove the Android waiting-for-connection capsule entirely; show the Wi-Fi glyph and status text as a plain row placed close to the connection card so accumulated snow can progressively cover it.
- Remove the extra 64 dp gap between the Android waiting status and the direct-connection card.
- Taper snowfall accumulation smoothly over the four edge segments on both platforms, preventing abrupt vertical snow cuts and making the snow meet the rounded connection-card corners naturally.
- Match Android's snow-contact and snow-surface corner radius to the 22 dp connection card radius.
- Add Android and Windows regression tests for snow tapering at both card edges.

## [4.3.9]

- Refine snowfall on Android and Windows with individually varied wind gusts, gentle vertical flutter, more natural drift, and a denser mix of flake sizes.
- Increase the snow surface profile from 32 to 64 segments so drifts, landing points, and the path carved by a snowball are more detailed.
- Make snowball building depend on real snow: rolling removes a rounded, radius-sized strip from the exact path under the ball, and the ball grows only in proportion to snow actually collected; bare areas do not create artificial snow.
- Keep snow removal local and add regression tests proving that snow outside the rolling footprint remains untouched and an empty surface cannot produce a snowball.

## [4.3.8]

- Increase Windows in-app updater download concurrency from four to six HTTP byte-range workers for large installers.
- Enable multiple HTTP/2 connections in the updater's connection pool so server stream limits do not unnecessarily serialize parallel range downloads.
- Add a regression test that verifies six range requests can run concurrently and still reassemble the installer byte-for-byte.
- Add a cancellable connection setup action to both Android and Windows while creating a group, preparing a QR scan, or completing QR pairing; cancellation returns to the initial connection screen and releases pending sockets and app-owned Wi-Fi services when no paired peers remain.
- Add a paired-device disconnect action to both platforms. Either endpoint can request disconnect, the other endpoint acknowledges it and removes the pairing, and the initial screen returns after the final paired device is removed.
- Show a localized “Connection disconnected” / «اتصال قطع شد» popup on both platforms for six seconds after local or remote disconnect.
- Remove the rounded Android waiting-status capsule and place the Wi-Fi glyph with its status text in a clean, unboxed 62 dp strip directly above the connection card, so accumulated snow gradually covers the label like the Windows greeting.
- Match the snowfall's surface and lower contour to the rounded top corners of the direct-connection card on both platforms, removing the floating straight edge and corner gaps; align snowflake landing, snowball resting, and brushing geometry with the same curved contour.
- Raise Android's snow-depth ceiling to match the Windows mound so the snowfall can progressively cover the status text.
- Add shared protocol tests for the new disconnect request and acknowledgement; keep the existing file-transfer command and transfer payload unchanged.

## [4.3.7]

- Fix Android snow gestures so touches outside recognized snow interactions no longer consume page scrolling.
- Localize the interactive snowfall setting in Persian and English.
- Match Windows snowfall to a time-based 30 FPS update loop; pause the Android and Windows effects when their screens are not active.
- Accumulate snow only when flakes land and make the snow pile affect rolling and thrown-snowball collisions.
- Expand the snow interaction over the entire app: build and keep multiple snowballs without a fixed count limit, drag any ball to any screen area, and flick it to throw or release gently to burst it at the chosen spot.
- Render wind-driven snowfall across the full app width on Android and Windows, with varied flake sizes, speeds, drift, and soft motion trails. Flakes build uneven 32-segment snow drifts only over the connection card; flakes in the empty side areas fade out as they reach the card's top edge instead of piling up over empty space.
- Keep snow brushing local to the area touched by the pointer or finger.
- On Windows, brush accumulated snow and resting snowballs away by moving the mouse over them without pressing any mouse button; ordinary controls remain unaffected.
- Center the Windows direct-connection screen, move transfer progress above it, place the snowfall along the card's top edge, hide the snow when a paired device is reachable, and show an English local-time greeting that changes each hour.

## [4.3.6]

- Bring the Windows conversation screen closer to Android with a compact connection header, live connection indicator, cleaner message bubbles, and a unified rounded composer with attachment and icon-only send actions.
- Show sender names only for incoming messages and render shared files with their matching image, video, audio, document, archive, or generic file icon, type, and size.
- Keep the existing chat message protocol, Wi-Fi connection flow, and file-transfer behavior unchanged.
- Stabilize the Windows home-page responsive layout by measuring the available scroll-viewer viewport instead of the content grid, preventing width feedback and layout jumps during resize.
- Mirror the Windows unread-conversation indicator on Android: pulse the home conversation shortcut for incoming text messages and received files while chat is closed, then clear it when the conversation is opened.
- Add optional interactive snowfall to both home screens: snow accumulates on the top connection card, horizontal dragging rolls a snowball, a second drag picks it up and a quick release throws it with gravity; it falls back onto the card and bursts into scattered snow on impact. An upward swipe clears the snow. The effect is off by default and controlled from Settings.

## [4.3.5]

- Mirror the Android soft button feedback on Windows with an optional, subtle press-scale animation preference.
- Add an optional Windows display-awake request that is active only during real incoming or outgoing file transfers and is released when transfer activity ends.
- Center the Windows connection status and show a green confirmation check when a paired device is reachable for sending.
- Extend the Windows transfer progress panel with queue position, live remaining-time estimates, and an explicit destination-verification state.
- Add the installed Windows application version to Settings using the version metadata from the running executable.
- Move Windows diagnostics to a collapsed section at the bottom of Settings, and add a «حذف» action for diagnostic logs.
- Add unit tests for reliable and unavailable Windows transfer-time estimates; keep the Wi-Fi protocol and transport logic unchanged.

## [4.3.4]

- Refine Android button and touch interactions with soft press-scale animations and an optional haptic-feedback preference.
- Add Android settings for motion, haptics, and keeping the display awake only while a file transfer is active.
- Move Android diagnostics to the bottom of Settings and make the section collapsed by default with an animated expand/collapse transition.
- Rename the diagnostic log removal action to «حذف».
- Center the Android connection status and show an animated check mark when a paired peer is reachable.
- Add a wide live Android outgoing-transfer banner with file name, queue position, progress percentage, estimated seconds remaining, and destination-verification status.
- Keep Android send progress independent from receive progress and cover the transfer-time estimate with unit tests.
- Keep Windows client sources and Wi-Fi connection and transfer behavior unchanged.
- Show the installed Android app version in Settings using the version reported by Android's package manager.

## [4.3.3]

- Simplify the Android home screen by removing redundant brand, hotspot-information, security-warning, and recent-activity sections; keep the Settings, Updates, and Conversation shortcuts free of button containers.
- Streamline Android Settings by removing the Security section and presenting update checking or installation as a compact inline action while preserving updater behavior and diagnostics.
- Refine Android conversations with a compact header, tighter message bubbles, less repeated sender text, and a unified attachment, message-input, and icon-only send bar with keyboard Send support.
- Classify common shared-file types from provider MIME metadata when available, with filename-extension fallback for images, videos, audio, documents, and archives; show matching type labels and icons, and keep unknown files generic.
- Add unit tests for MIME-first classification, extension fallback, document and archive types, and unknown files.

## [4.3.2]

- Probe the selected phone-hotspot gateway, saved peer address, and UDP-discovered address with TCP Ping/Pong; classify timeout, refusal, wrong identity, missing Pong, subnet mismatch, and invalid candidates without logging raw IP addresses.
- Separate a recently observed inbound paired phone from an outbound-confirmed transfer destination; keep queued files while requiring a successful paired-identity probe before sending.
- Bind the Android TCP receiver to all local interfaces while accepting connections only from live Wi-Fi subnets; process each connection concurrently and serialize only incoming file approvals/transfers.
- Keep Windows and Android Ping/Chat responsive while an incoming-file approval is pending; bound Windows approval dialogs to 60 seconds and update peer lists without clearing/rebuilding them.
- Rebind the Android receiver only after its previously bound Wi-Fi address is no longer assigned; add privacy-safe connectivity snapshots and receiver-start diagnostics.
- Start Android receiving after successful QR pairing or phone-to-PC file sending when the receiver is not active; correct the merged-branch cleanup shell continuation.

## [4.3.1]

- Keep a recently verified paired phone visible in the Windows device list during short discovery gaps, scoped to the same active Wi-Fi address and a 90-second freshness window.
- Ignore the Windows PC's own UDP discovery response and report paired, unpaired, local, TCP-recovered, and temporarily retained device counts separately.
- Record actionable reasons when the Windows TCP paired-device fallback cannot confirm a phone, without changing the Wi-Fi wire protocol or file-transfer behavior.

## [4.3.0]

- Refine the Windows direct-connection screen by moving paired-device discovery into the connection card and removing redundant hotspot guidance.
- Rework the Windows settings dialog as a Persian, right-to-left interface with Persian labels and the shorter title «تنظیمات».
- Add a blinking Windows conversation indicator for incoming messages and shared files; clear it when the conversation is opened.

## [4.2.5]

- Listen for Android UDP discovery on a wildcard socket while responding only to requests from the active Wi-Fi subnet.
- Refresh the Windows paired-phone address from valid incoming ping, chat, and file-transfer traffic on the selected Wi-Fi subnet.
- Add Android and Windows subnet-validation tests for the revised discovery and address-refresh behavior.

## [4.2.4]

- Fix Windows paired-phone discovery when opening the conversation or sending files, and keep queued files while the app searches for the paired phone.
- Keep Wi-Fi service activation tied to an explicit user action; no automatic listener startup at app launch.

## [4.2.3]

- Remove repeated explanatory text and decorative captions across Android and Windows screens.
- Shorten connection, conversation, permission, and diagnostics copy while keeping essential actions and transfer statuses.
- Correct the Android settings security label to reflect the current unencrypted Wi-Fi transport.

## [4.2.2]

- Move the Android Conversation shortcut into the top app bar, matching the Windows client and removing the separate home-screen conversation card.

## [4.2.1]

- Keep the Android incoming-file approval dialog visible over the Conversation and Settings screens, so a Windows-to-Android transfer can be approved without returning to Home.

## [4.2.0]

- Add a dedicated conversation page on Android and Windows with two-way text messaging between paired devices, message bubbles, timestamps, connection status, and a message composer.
- Add a bounded UTF-8 chat frame to the existing TCP transport, with receiver acknowledgement before a sent message is recorded on the sender; reject malformed, empty, or oversized payloads.
- Add an in-conversation file attachment action and show sent and received files as categorized message cards with names, sizes, sender, and time.
- Keep the existing QR pairing, Wi-Fi hotspot transport, file approval, SHA-256 file verification, and Android 10+ / Windows support. Chat and file traffic remain unencrypted in this diagnostic transport; use only a private hotspot and do not send sensitive content.

## [4.1.2]

- Show the Android receiver's actual bound hotspot IPv4 address and TCP port in the Wi-Fi status, and display network-interface diagnostics when no usable Wi-Fi/hotspot address is found or listener binding fails.
- Recognize the additional `p2p` interface-name prefix when selecting Android Wi-Fi interfaces, while keeping the existing conservative interface checks.
- When Windows accepts an incoming transfer command from an already-paired Android device, save the sender's actual IPv4 address and refresh paired-device discovery so the device list can recover from a stale or empty state.
- Keep the existing v4.1.1 Wi-Fi recovery behavior, two-way transfer flow, Android 10+ support, and plaintext-transport security limitations unchanged.

## [4.1.1]

- Debounce Windows Wi-Fi route-change notifications for 2.5 seconds, keep the current session when its exact route returns, and attempt a controlled rebind when the hotspot assigns a new address. A later network event retries recovery if the route was temporarily unavailable.
- Keep Android UDP discovery alive after transient socket errors by closing and rebinding the discovery socket on the same selected hotspot IPv4 address, retrying every second while the receiver remains active.
- Enable TCP keep-alive and TCP_NODELAY on accepted and outgoing transfer/pairing sockets on both platforms. Add a paired-device TCP Ping/Pong fallback that checks only the last-known peer IP on the selected Wi-Fi subnet when UDP discovery does not find it; continue to use subnet-directed UDP broadcast only.
- Normalize Windows paired-peer addresses to stable IP addresses and migrate older saved IP:port endpoint strings for the TCP fallback.
- Add an Android connected-device foreground service that owns the local-only hotspot reservation during active receiving, holds Wi-Fi and renewable one-hour partial wake locks, and displays an ongoing notification while Swift Share is backgrounded. The service reduces sleep-related interruptions but cannot prevent Android from stopping the hotspot or terminating the app.
- Add Android and Windows regression tests for the Ping/Pong peer identifier and legacy saved-address parsing. Update transport, background-service, and security documentation. The v4.1.0 plaintext transport and its security warnings are unchanged.

## [4.1.0]

- Remove the P-256 ECDH, HKDF-SHA-256, pairing-key HMAC, and AES-256-GCM record layer from Android and Windows Wi-Fi sessions. Both apps now exchange peer identity, commands, file headers, and file payloads directly over plaintext TCP for connection diagnosis. QR pairing UI, per-file receiver approval, and SHA-256 accidental-corruption checks remain. Pairing tokens are also stored locally as plain text; plaintext network traffic is visible and modifiable by devices with access to the hotspot. Existing encrypted pairing records are discarded, so pair both devices again. Do not send sensitive files and use only a private hotspot.

## [4.0.9]

- Add a connected-device share conversation on Android and Windows. Each successfully received file appears as a message with its name, sender, received time, size, and a clear image/video/audio/document/archive/file category; selecting a message opens the received file with the device's default app. Keep the latest 40 received items for the current app session without changing the encrypted transfer protocol or per-file approval.

## [4.0.8]

- Keep Android's already-bound hotspot listener alive when the OS briefly exposes additional Wi-Fi interfaces; retain strict selection when choosing a new interface and add regression coverage for the existing binding.
- Extend the bounded pre-authentication socket window to 30 seconds and switch authenticated incoming sessions to the 120-second transfer idle timeout before command handling and approval.
- Show a dedicated Windows transfer panel with the current filename, animated progress, percentage, and sent/total byte counts; keep Android's progress bar visible from the start of an active send and show the filename in its status.
- Share diagnostics as bounded plain text and add one-tap copy-to-clipboard controls, avoiding unsupported file attachments in messaging apps.

## [4.0.7]

- Add a polished Windows in-app update panel with a live download progress bar, percentage, and clear download, verification, and installation stages in Persian and English.
- Allow users to cancel an in-progress Windows update download; the incomplete temporary download is removed safely and the update remains available to retry.

## [4.0.6]

- Replace the Windows upgrade-test dependency on a hard-coded v4.0.3 installer with the newest published stable release below the build version, validating the prior release's own GitHub SHA-256 digest.
- Make Windows installer rollback restore a staged and verified backup of the complete previous installation directory, including WinUI resources and runtime dependencies, instead of restoring only the main executable.
- Align Android sender buffering with the 64 KiB authenticated-record size to reduce unnecessary small encrypted-record writes during large file transfers.
- Extract Android content-provider preparation and transactional Downloads receiving from MainActivity into a dedicated file-transfer engine.
- Extract the Android unacknowledged-send queue into a focused, unit-tested component and split Settings and shared text composables out of the large home-screen file.
- Reduce Android QR bitmap composition overhead by using a single bulk pixel update.
- Add regression coverage for ordered queue acknowledgements and full Windows installation rollback.

## [4.0.5]

- Keep only files that have not yet been acknowledged in Android and Windows send queues, preventing completed files from being retransmitted after a later item fails or is cancelled; guard Android against duplicate rapid starts, let users resume pending files from Send, and pause automatic Windows retries until the user resumes.
- Stream Android content-provider files in two passes instead of staging a full duplicate in app cache; verify the second-pass byte count and SHA-256 before reporting success.
- Bound unauthenticated incoming identity and secure-handshake socket reads, then restore the normal transfer idle timeout only after peer authentication and user approval.
- Enforce the transfer protocol's 255-byte UTF-8 filename limit on both platforms without splitting Unicode code points.
- Restore a previously verified Android update package when the app returns from the system installer, and remove orphaned or obsolete pending package files.

## [4.0.4]

- Unify the Android and Windows header identity with the same four-dot Swift Share mark, matching settings controls, and a consistent neutral/available update indicator.
- Reduce visual container density: flatten Android hotspot, security, activity, device, update, and settings sections; remove secondary Windows dashboard cards and nested status frames.
- Standardize button sizing, corner radii, and shared dark navy, cyan, and mint accents across both clients.
- Improve small-text readability for Android connection steps and diagnostics, and Windows dashboard labels; group and refine the Windows settings dialog.
- Replace decorative Windows text symbols with Segoe Fluent icon glyphs while preserving the native Windows title bar controls.
- Replace the old Wi-Fi launcher artwork with the same four-dot mark on Android and Windows; verify both platform icon assets in CI.


## [4.0.3]

- Refresh the Android home screen and Windows WinUI dashboard with a consistent visual system, clearer hierarchy, balanced spacing, and responsive two-column/stacked layouts.
- Resolve Android Wi-Fi interfaces using platform-reported Wi-Fi transport metadata as well as a conservative OEM SoftAP naming fallback; include privacy-safe interface diagnostics when hotspot setup times out.
- Track the exact Windows Wi-Fi adapter and bound IPv4 address so unrelated VPN/Ethernet/other-adapter notifications no longer interrupt an otherwise healthy transfer session.
- Add regression tests for platform-reported Android Wi-Fi interface names and Windows bound-route change handling.

## [4.0.2]

- Start Windows Wi-Fi listeners and discovery only after an explicit user action; remove automatic startup/retry on arbitrary Wi-Fi routes.
- Stop Windows sockets, discovery, pending transfers, and stale invitations after any network-address change; require an explicit group/search action before restarting.
- Recover Android group creation when a LocalOnlyHotspot reservation starts but no usable IPv4 interface or receive sockets become ready; close the reservation before offering the manual system-hotspot settings fallback.
- Add regression tests for explicit Windows service activation and Android manual-hotspot fallback decisions; update network and security documentation to match the enforced behavior.

## [4.0.1]

- Bind Android and Windows discovery senders and outbound pairing/file-transfer sockets to the selected phone-hotspot Wi-Fi interface; send discovery only to that interface's subnet-directed broadcast and remove global/cross-adapter discovery.
- Replace Android's private-subnet scoring with fail-closed selection of one unambiguous Wi-Fi IPv4 interface, including target-subnet matching and broadcast-address validation.
- Close Android receive/discovery sockets when the local-only hotspot stops and monitor manual-hotspot address changes so stale listeners are restarted on the current interface.
- Add regression tests for ambiguous Android interfaces, subnet selection, and Windows directed-broadcast calculation and subnet-mask validation.
- Update transport and security documentation to describe interface-bound discovery and its remaining local-subnet metadata exposure.

## [4.0.0]

- Bind Android TCP/UDP receive and discovery listeners to the selected hotspot IPv4 address; start them only after the hotspot interface is available.
- Bind Windows TCP/UDP transfer services to the active phone-hotspot Wi-Fi interface, retry service startup when the hotspot appears, and rebind after network changes.
- Split the Android Compose screens and reusable UI components out of MainActivity; separate the WinUI window's connection, transfer, settings, and update code into focused partial files.
- Make the WinUI layout responsive by stacking the main panels on narrow windows.
- Remove the remaining WPF dependencies from the Windows app's updater error dialogs and test project; use native Win32 error dialogs and Windows imaging APIs with ZXing for QR regression tests.
- Fix Android versionCode generation to prevent collisions and validate supported semantic-version ranges.
- Add regression coverage for Android hotspot subnet selection, Windows service binding, QR readability, updater behavior, and the absence of WPF dependencies.
- Preserve QR pairing, the existing encrypted cross-platform Wi-Fi transfer protocol, SHA-256 verification, user approval for incoming files, settings, and in-app updates.

## [3.5.13]

- Replaced the Windows WPF desktop client with a WinUI 3 / Windows App SDK interface while retaining the standard Windows title-bar controls.
- Removed the Android browser-based Web Share server, home-screen card, controls, and dedicated tests.
- Preserved direct Android-to-Windows and Windows-to-Android Wi-Fi transfer, QR pairing, encrypted sessions, SHA-256 verification, diagnostics, settings, and in-app updates.
- Split shared transfer, security, preferences, diagnostics, and update logic into the reusable Windows core library.
- Fixed JSON persistence for language, diagnostics, save-folder, update, and paired-device settings, with a regression test for round-trip serialization.

## [3.5.12]

- Added phone-hosted WebShare: a browser-based local transfer page for devices connected to the phone's Wi-Fi hotspot, allowing uploads to the phone and downloads from it without a Windows client or internet connection.
- Added a temporary authenticated QR/link for browser access, upload progress, safe file naming, and explicit server start/stop controls.
- Preserved the existing app-to-app Wi-Fi transfer flow.

## [3.5.11]

- Fixed Android Keystore AES-GCM pairing persistence by allowing the Keystore to generate the encryption IV, resolving Huawei EMUI 12 `Caller-provided IV not permitted` failures.
- Select the Android local IPv4 interface by matching the Windows QR target subnet before binding the pairing socket, avoiding accidental binding to an unrelated network interface.

## [3.5.10]

- Changed Android group joining to open the QR scanner directly without opening Wi-Fi settings or shutting down an active phone hotspot.
- Preserved an app-managed local-only hotspot when switching to QR joining.
- Bound outbound QR pairing to the phone's active local Wi-Fi/hotspot IPv4 address when available and added connection diagnostics.

## [3.5.9]

- Fixed QR re-pairing so a fresh invitation secret replaces a stale saved pairing key on both Android and Windows.
- Added an explicit authenticated pairing-request identity while keeping the existing transfer identity format compatible.
- Stopped requesting Android LocalOnlyHotspot automatically at app startup; hotspot hosting now starts only after the user chooses Create group.
- Improved discovery diagnostics and suppressed expected socket-close noise during receiver shutdown.

## [3.5.8]

- Restored visible Windows caption controls for minimize, maximize/restore, and close, with standard resize and drag behavior.
- Reworked the Windows group invitation layout so the QR stays fully visible on laptop displays; increased QR resolution and added a display-size decode regression test.
- Added dedicated C/C++ and Python source-file filters to the Windows send picker while keeping the all-files option.

## [3.5.7]

- Removed the Windows encrypted-record writer's stack allocation analyzer warning without changing the wire format.
- Updated the Windows installer architecture declaration to support x64-compatible Windows systems, including ARM64 Windows 11 emulation.
- Refreshed the CI and release actions to the supported Node.js 24 runtime line.


Release notes are maintained per version. The release workflow reads the section matching the exact value in the root `VERSION` file. Add a new `## [x.y.z]` section before preparing each release.

## [3.5.6]

- Accelerated Windows installer downloads with up to four parallel HTTP byte ranges when supported by the download host, while retaining sequential fallback and SHA-256 verification.


## [3.5.5]

- Prevented a false "Group ready" state when either the Windows TCP transfer listener or UDP discovery socket cannot start; both sockets now start atomically and partial startup is cleaned up.
- Replaced the hard-coded 192.168.137.x address preference with explicit active Wi-Fi gateway selection; ambiguous multiple Wi-Fi routes now ask the user to keep only the phone hotspot connected.
- Centralized Windows QR rendering and added automated checks for the generated high-resolution PNG, invitation parsing, socket-start rollback, and address selection.
- Added shared protocol conformance vectors exercised by both Kotlin and C# tests for QR invitation, device discovery, peer identity, and authenticated pairing proofs.

## [3.5.4]

- Removed the legacy Bluetooth transport implementation, controls, Android permissions, Windows dependency, and obsolete Bluetooth settings; existing transport preferences are normalized to Wi-Fi.
- Fixed the Windows group invitation QR layout with a larger dedicated panel, high-resolution rendering, and the required quiet zone to prevent clipping.
- Simplified group creation, joining, and connection status text in Persian and English while preserving encrypted pairing and two-way file transfer.

## [3.5.3]

- Increase the Windows in-app updater's reusable download and file buffers from 1 MiB to 5 MiB, with regression tests for the configured buffer size.

## [3.5.2]

- Export diagnostic logs from Android and Windows as a single UTF-8 `.txt` report containing application metadata and retained log files.
- Align the Wi-Fi protocol and security documentation with QR-based remembered pairing, paired-session authentication, and the unpaired eight-digit verification flow.
- Clarify Android local-only hotspot startup requirements and the manual system-settings fallback.
- Generate stable GitHub Release notes from this exact changelog section so the in-app updaters display the changes belonging to the released version.
