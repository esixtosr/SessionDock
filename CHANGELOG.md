# Changes

## 0.1.0-preview.6

- Search and clear the library, use keyboard shortcuts on cards, switch layouts and see addresses in a wider list. Large groups load in batches.
- Keep the PC name, credentials, Save and Cancel within reach. Show field corrections inline. Use plain-language audio and keyboard choices.
- Cancel an attempt or retry from the session window. Try another account once without changing the saved one. Reopen edited destinations before retrying.
- Remove stale previews when destinations, accounts or gateways change. Skip capture for alternate accounts and all-monitor sessions.
- Request all monitors in full screen on compatible setups. Two-display remote testing is still required.
- Set a Quick Launcher shortcut, reopen a running library and check for new versions from About. Startup version checks are off by default.
- Save group order in one transaction. Review and restore a local backup in Settings. Restores require new passwords and sharing approval.
- Check files before per-user installation, preserve an earlier installation during failed updates and support reinstalling a missing executable. Bundle the x64 .NET 10.0.16 runtime.
- Add Windows coverage for upgrade from Preview 2, rollback, the installed app, canceled sign-in, shortcuts and a synthetic 1,000-PC library. See [verification](docs/VERIFICATION.md) for results and live-session gaps.

## 0.1.0-preview.5

- Replace the SD badge with an original navigation symbol.
- Give search a dedicated row; use compact card actions, stronger headings and 16:9 preview areas.
- Theme checkboxes and move unavailable General settings into a collapsed section.
- Keep SessionDock branding while a distinctive replacement name is selected.

## 0.1.0-preview.4

- Portfolio-inspired navy/teal theme, rounded controls, clearer navigation, search hint and refined PC cards.
- Matching light palette, visible keyboard focus states, retained system high-contrast brush mapping.
- PC editor action buttons stay visible while settings scroll; dropdown/theme UI checks added.

## 0.1.0-preview.3

- Visible version in the library footer and Settings > About, with copyable build/location details.
- Numbered Windows downloads that extract once; installer and Installed Apps version read from the running app bundle.
- Package/binary version agreement and About-version UI checks.

- Add Windows compositor capture for RDP renderers that return blank native redraws; expose preview capture status in Connection details.

- Optional encrypted last-session previews with timestamps, clear control and computer illustration fallback.
- Shorter normal connection status; detailed warnings remain visible.
- Synthetic capture/privacy/cache and preview preference UI checks. Real RDP capture remains conditional on the installed renderer.


## 0.1.0-preview.2

First public testing preview. The goal is a Windows connection manager with a saved-PC workflow inspired by Windows App on Mac.

Includes the native PC library, groups/favorites/search, saved settings, credential profiles, integrated RDP session code, import/export, backups, and optional per-user installation. Adds a simple testing guide and GitHub forms for problems and suggestions.

This is not a complete feature-parity release. Real RDP sessions and host-dependent settings still need feedback from Windows testers. See [verification](docs/VERIFICATION.md) for observed results and [feature status](docs/CAPABILITIES.md) for unavailable features.
