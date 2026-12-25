# SessionDock

Save Remote Desktop connections on Windows, find a PC by name and open it in its own window. SessionDock follows the card layout of Windows App on Mac, with native Windows controls. It’s an independent project for people who already use Remote Desktop.

**[Download SessionDock for Windows x64 · Preview 6](https://github.com/esixtosr/SessionDock/releases/download/v0.1.0-preview.6/SessionDock-v0.1.0-preview.6-win-x64.zip)**

[Release notes and checksums](https://github.com/esixtosr/SessionDock/releases/tag/v0.1.0-preview.6) · [Five-minute test](docs/TESTING-FOR-FRIENDS.md) · [Report a problem](https://github.com/esixtosr/SessionDock/issues/new?template=bug_report.yml)

## Get started

1. On **Windows 11 x64**, right-click the downloaded ZIP and choose **Extract All** into a new folder.
2. Open **SessionDock.exe**. Leave the other files in place. The ZIP includes the runtime. To add a Start menu shortcut, exit SessionDock and run **Install.cmd**.
3. Choose **Add → Add PC** or press **Ctrl+N**. Enter the name or address of a PC you have permission to use. Give it a friendly name and leave **Credentials** on **Ask when required**.
4. Choose **Save**. Double-click the card to sign in. Use **Disconnect** to leave the session without requesting a sign-out.

The remote computer must already accept Remote Desktop connections. Connect your VPN first if you normally use one. If a certificate warning is unexpected, cancel and check with the person who manages the PC.

**This testing preview is unsigned.** If Windows blocks it, leave your security settings in place and report the message. If you already have SessionDock, [back up and update](docs/USER-GUIDE.md#install-or-update) before testing.

![The SessionDock Devices library on Windows with one fictional Office PC, search, Favorites, and a switch to list view](docs/images/library.png)

## Everyday use

| I want to… | How |
|---|---|
| Find a saved PC | Press **Ctrl+F** and search by name, address, group or account label. Press **Down** and **Enter** to open a result. |
| Change a connection | Select a card and press **F2**, or open its **···** menu. Changes apply the next time you open the PC. |
| Organize several PCs | Use the star for Favorites. Add a group from **Add**, then right-click a card to move it. |
| Use a different account once | Choose **Use different credentials** on a disconnected PC. **Retry** returns to the usual account. |
| Check for a newer build | Open **Settings → About → Check for updates**. Automatic checks are optional and off by default. |

[See the PC editor](docs/images/editor.png) · [See list view](docs/images/list.png) · [Full user guide](docs/USER-GUIDE.md)

## What stays on this PC

SessionDock stores your library under your Windows account. Saved passwords go into Windows Credential Manager. Backups and exports contain PC and account names, so keep them private. Restoring a backup or importing profiles requires re-entering passwords.

Last-session images are optional. Enable them in **Settings → Personalization** only if you want remote screen contents saved. Windows encrypts images for your account. **Clear previews** deletes them and stops capture.

## What still needs testing

The Windows checks exercise the app, storage, installer and Microsoft’s Remote Desktop control using test data. They stop before any real sign-in. Feedback on everyday Windows 11 use, sleep and reconnect, gateways, device sharing, screen scaling and the all-monitors preview is especially useful.

**Unavailable** features include selected-folder and read-only sharing, one-way clipboard, cameras, remote DPI optimization and session-only mouse swapping. Workspaces and published apps are deferred. See the [capability list](docs/CAPABILITIES.md) and [verification report](docs/VERIFICATION.md).

## Send feedback

Open **Settings → About → Copy version details**. Tell us what you tried, what happened and what you expected. [Send feedback](https://github.com/esixtosr/SessionDock/issues/new?template=bug_report.yml) or [suggest an improvement](https://github.com/esixtosr/SessionDock/issues/new?template=feature_request.yml). Issues are public. Leave out passwords, private addresses, account details, remote screen contents and backup files.

## For developers

SessionDock uses C#, .NET 10, WPF, SQLite and the Microsoft RDP control installed with Windows. The build generates the Windows interop wrapper locally. The numbered download includes the compiled Windows app.

[Build instructions](docs/BUILDING.md) · [Windows workflow](https://github.com/esixtosr/SessionDock/actions/workflows/windows.yml) · [Engine](docs/ENGINE.md) · [Backlog](docs/BACKLOG.md) · [19 reference views](docs/SCREENSHOT-MATRIX.md) · [Acceptance tests](docs/WINDOWS-ACCEPTANCE.md) · [Changes](CHANGELOG.md) · [Third-party notices](THIRD-PARTY-NOTICES.md)
