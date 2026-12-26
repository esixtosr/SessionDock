# SessionDock implementation backlog

Preview 6 focuses on saved PCs. **SOURCE** means the implementation is present. **PASS** refers only to the specific recorded test in [Verification](VERIFICATION.md). **REPORTED** refers to an earlier tester’s experience. **OPEN** and **BLOCKED** mark remaining work and missing prerequisites. Cloud work is **DEFERRED**.

## Milestone 0 — Windows engine foundation

| ID | Work and dependency | Exit evidence | Status |
|---|---|---|---|
| E01 | Integrated AxHost, UI thread and native events | Login, keyboard and mouse, clean close | Earlier activation and cleanup PASS. Interactive login REPORTED. Repeat with the current build. |
| E02 | Reproducible Windows interop generation and ABI check | Generated wrappers from installed Microsoft DLL; build/control versions recorded | PASS for recorded Windows build; see VERIFICATION.md |
| E03 | Independent session windows | Two logins, deliberate disconnect without automatic retry or sign-out | Multiple sessions and disconnect REPORTED. Verify during interruption. |
| E04 | Security decisions, incorrect credentials, reconnect | No bypass; no retry loop after rejection; actionable redacted error | SOURCE. Windows cancellation before sign-in PASS. Interactive authentication and reconnection tests required. |
| E05 | Capability investigation | Matrix records API, installed versions and observed effects | SOURCE. Record remote effects separately from local requests. |
| E06 | Selected folders, read-only access, one-way clipboard and mouse swap | Prove boundaries and permissions from the remote side | OPEN. Disabled in this engine. See P02 for preview capture. |
| E07 | Installed activation and vault access | Test package launches control and reads app-owned credential | Installed UI, separate WPF activation and temporary vault probe PASS. Installed RDP/vault integration still required. |

The integrated ActiveX control remains the PC engine. This milestone stays open until installed sessions and outstanding remote features have been tested on authorized hosts.

## Milestone 1 — Persistent PC library (depends E01 source, no network needed)

| ID | Work | Exit evidence | Status |
|---|---|---|---|
| L01 | Endpoint parser and profile validation | DNS, IPv4, bracketed IPv6, custom ports; malformed input rejected offline | SOURCE + automated tests |
| L02 | SQLite schema, transactions, versioning, backup and restore review | Restart retains profiles/settings; invalid references roll back; migration backup | SOURCE + automated tests |
| L03 | Navigation, grid/list, selection and profile actions | Save, edit, duplicate, move, cancel and remove consistently in both views | SOURCE. Preview 6 save, cancel, search, restart and view switching PASS. Expand UI coverage. |
| L04 | Search, grouping, sorting and favorites | Search and clear preserve group state. Group deletion keeps PCs. | SOURCE. Check Ctrl+F, Down, Enter, F2 and focus after refresh. |
| L05 | Scale and accessibility | Large library, Narrator and 100/150/200% scale | PASS for a synthetic 1,000-PC library on hosted Windows. Full scrolling, Narrator and keyboard review OPEN. |

## Milestone 2 — RDP MVP (depends E01–E04, L01–L04)

| ID | Work | Exit evidence | Status |
|---|---|---|---|
| M01 | Prompted, saved and one-time accounts | Verify temporary credentials leave the saved account and gateway untouched | Preview 6 temporary vault probe and canceled sign-in PASS. Repeat with a real host and installed build. |
| M02 | Connect/focus windows, event status, saved logon timestamp | Successful logon event only updates active status and last-connected | SOURCE; Windows integration required |
| M03 | Display/clipboard/audio and full-screen return | Demonstrated remote effects, keyboard escape and reconnect/disconnect behavior | SOURCE; Windows integration required |
| M04 | Failure, cancellation and retry | Cancel before sign-in, alternate credentials, wrong password, certificate warning, offline host, network loss, sleep/resume | SOURCE. Interactive failure and recovery tests OPEN. |

## Milestone 3 — Configuration and shared managers (depends M01–M04)

| ID | Work | Exit evidence | Status |
|---|---|---|---|
| C01 | Four-tab editor with atomic Save and detached drafts | All fields retained; running sessions use frozen connection-time options | SOURCE; Windows UI test required |
| C02 | Nine reference categories plus About | Back/forward, version, persistent preferences and clear limitations | Preview 6 navigation, appearance and keyboard defaults PASS. Verify history with a keyboard. |
| C03 | Credentials/groups/gateway managers | Stable-ID edits; confirmed deletion identifies affected PCs; explicit clear password | Preview 6 empty account editor cancellation and gateway save/reopen PASS. Verify saved password edits, removal and gateway authentication. |
| C04 | Resolution manager and defaults | 23 presets; uniqueness/range checks; removed preset does not erase PC dimensions | SOURCE + automated tests |
| C05 | Gateway, admin mode, redirection and multiple monitors | Confirm each effect remotely under the target policy | SOURCE for native requests. Two-display test OPEN. Remote DPI unavailable. |
| C06 | Keyboard routing and Quick Launcher shortcut | Remote terminal Ctrl+C, Windows/Alt routing, registration, conflict and removal | Registration, competing registration and release PASS. Interactive keyboard tests OPEN. |

## Milestone 4 — Reference workflow and parity (depends C01–C06)

| ID | Work | Exit evidence | Status |
|---|---|---|---|
| P01 | Inspect and compare all 19 screenshots | Per-image differences in SCREENSHOT-MATRIX.md and side-by-side Windows captures | BLOCKED: images not supplied in accessible files |
| P02 | Opt-in last-session images | Verify cropping, encrypted cache, deletion and skipped captures | Earlier synthetic probe PASS. Real images on two PCs and restart/clear REPORTED. Full screen, lock, minimize and alternate-account checks OPEN. |
| P03 | Tray, notices, theme and full-screen bar | Exit with active sessions, manual and optional startup checks against GitHub Releases, display contrast | SOURCE. Check offline behavior and tray restore on Windows. |
| P04 | Exact folders/read-only, directional clipboard, session mouse swap | E06 proof plus backend implementation and UI tests | OPEN parity gates |
| P05 | Responsiveness and native accessibility | 1280×720; text/display scaling; Narrator; high contrast; substantial sample library | OPEN Windows validation |

## Milestone 5 — Installable release (depends all claimed features passing)

| ID | Work | Exit evidence | Status |
|---|---|---|---|
| R01 | Reproducible solution, dependency locks, Windows CI | Clean Windows restore/build/tests; dependency audit; source/binary hashes | PASS for recorded Windows build; see VERIFICATION.md |
| R02 | Portable download and per-user setup | Fresh installation, Preview 2 upgrade, failed upgrade rollback, uninstall | SOURCE. Preview 6 fresh setup, repair, Preview 2 upgrade, rollback and removal PASS on hosted Windows. Verify with real data on Windows 11. SDK pack/unpack PASS. MSIX deployment OPEN. |
| R03 | Import/export and recovery | Strict allowlist, review, no auto-connect or passwords; backup reopens | SOURCE + automated tests |
| R04 | Setup, user guide, notices and acceptance report | User can build/install/connect/disconnect/restart and report evidence | SOURCE; user validation pending |
| R05 | Release signing/security update baseline | Supported patched SDK/runtime, trusted signature, clean-machine acceptance | OPEN; unsigned public testing preview; production signing and clean Windows 11 acceptance remain |

## Milestone 6 — Beyond saved PCs

Workspace feeds, identity/token storage, AVD/Windows 365, RemoteApps, Teams optimization and enterprise media integrations are **DEFERRED**. Apps navigation explains this. No fake resources or third-party wallpaper assets ship.

## How to help test

Start with the [short tester guide](TESTING-FOR-FRIENDS.md). Record the exact build, Windows version and observed behavior using the [Windows checklist](WINDOWS-ACCEPTANCE.md). See [Verification](VERIFICATION.md) for the earlier tester reports, automated checks and remaining gaps.
