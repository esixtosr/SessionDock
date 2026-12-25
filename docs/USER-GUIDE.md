# Using SessionDock

SessionDock keeps your Remote Desktop PCs together on Windows 11 x64. You can organize and edit them offline. To connect, the remote computer must accept Remote Desktop connections and your account must have access. Use your usual VPN or Remote Desktop Gateway if required.

## Install or update

1. Download **SessionDock-v0.1.0-preview.6-win-x64.zip** under **Assets** on the [Preview 6 release page](https://github.com/esixtosr/SessionDock/releases/tag/v0.1.0-preview.6). Choose **Extract All** into a new folder. The ZIP includes the Windows runtime.
2. If updating, choose **Settings → General → Back up database** first. Finish any remote work, then choose **Exit SessionDock**. If the tray launcher is on, closing the library alone leaves the app running.
3. Run **Install.cmd** in the new folder to add SessionDock to Start for your Windows account. To run without installing, open **SessionDock.exe** from the extracted folder instead. Keep its other files with it.
4. Open **Settings → About**. Check the version and the location of the running copy, especially if you also kept an older portable folder.

This preview is unsigned. Windows may show an unknown publisher warning. If setup is blocked, keep your security settings in place and [report the message](TESTING-FOR-FRIENDS.md#send-feedback).

Setup checks the extracted files before replacing the installed copy in `%LOCALAPPDATA%\Programs\SessionDock`. If verification fails, download and extract a fresh ZIP. If setup reports a restored installation, close any open copies and retry. Upgrading from Preview 2 leaves the old program folder under `%LOCALAPPDATA%\Programs\SessionDock.previous-…` because that version lacked a file list. Review it before removing it. Your library lives separately.

For later versions, choose **Settings → About → Check for updates**. To check at launch, enable **Settings → Notifications → Check for new versions at startup**. The check reads the project's public release list from GitHub without sending your PC library or passwords. **Open downloads** opens [GitHub Releases](https://github.com/esixtosr/SessionDock/releases). You decide when to download and install an update.

## Save and find a PC

1. Choose **Add → Add PC** or press **Ctrl+N**. Enter a computer name, IPv4 address or bracketed IPv6 address. Append `:port` for a custom port.
2. Leave **Credentials** on **Ask when required** for your first connection. Set a friendly name and group. Review the four tabs, then choose **Save**. Cancel discards the PC draft.
3. Double-click the card or select it and press **Enter**. A second connect action brings its existing window forward. Open another PC to work in two sessions.

**Ctrl+F** searches names, hosts, groups and credential labels. Press **Down** to focus a result, **Enter** to connect or **F2** to edit. **Esc** clears the search while the search field has focus. Matching PCs in collapsed groups are visible while searching. Switch between grid and list, or sort by name, last connection or date added.

Right-click a PC to duplicate, favorite, move, export or delete its profile. **Favorites** shows the same saved PCs. Deleting a profile leaves the remote computer alone. Removing a group moves its PCs to **Saved Devices**.

## Sign in and recover a connection

**Ask when required** prompts for this connection only. To reuse an account, open **Settings → Credentials → Add**, save a label and username, and select the account when editing the PC. You can enter `DOMAIN\user` or `user@domain` and leave the separate domain field blank.

SessionDock stores saved passwords in Windows Credential Manager for your account. Editing a shared credential affects future connections to every PC and gateway that uses it. Leaving the password blank while editing preserves the saved password. Select the clear-password checkbox to remove it. Removing the whole credential switches affected entries to prompting.

| If this happens | What to do |
|---|---|
| A saved password has changed | Choose **Use different credentials** from a disconnected PC's menu or the recovery screen. This tries the destination account once. The saved PC and gateway credentials stay unchanged. To keep a new password, edit the shared credential separately. |
| The network drops | Check the network and VPN. If automatic reconnect is on, the app can try again after a completed sign-in. Choose **Cancel reconnect** to stop. **Retry** starts a new attempt using the PC's usual credential choice. |
| The saved PC changed | Close the session window and reopen it from the library to load its latest settings. |
| You see a certificate warning | Cancel if the identity is unexpected or uncertain. Verify the computer name and certificate with its administrator. **Strict** is the default. The optional **Interactive** setting lets Windows show warnings where policy allows. See [certificate authentication](CERTIFICATE-AUTHENTICATION.md). |
| The session never becomes usable | Open **Connection details** and note the status or error code. Remove the endpoint and account details before sharing feedback. |

For a Remote Desktop Gateway, add the service in **Settings → Gateways**, then choose it under the PC's **General** tab. Its credentials are separate. Enter the gateway's DNS name or IPv4 address without a custom port. Bypass asks Windows to try a direct connection first. Removing a gateway asks you to confirm which PCs will connect directly.

## Work in a session

**Connected** appears after Windows reports a completed sign-in. **Disconnect** ends the connection without requesting a remote sign-out. The remote computer's own policies can still end an idle or disconnected session.

- **Display** lets you request a resolution. Fit scales the existing image. Resize asks the remote PC to change its desktop dimensions. If the request fails, keep working at the existing size.
- **Use all monitors in full screen (preview)** requires at least two displays, compatible Windows controls and host support. Windows manages the layout in this mode. If unavailable, turn it off in **Display**, save and reopen the PC. Actual multi-monitor behavior needs testing.
- **Ctrl+Alt+Break** toggles native full screen where supported. **Ctrl+Alt+Left** or **Ctrl+Alt+Right** can return focus to the local toolbar. Use **Ctrl+Alt+End** in the remote desktop for its Windows security screen. Choose Windows and Alt key routing in **General**.
- **Devices & Audio** controls clipboard, printer, smart card, microphone and audio requests. The host can restrict them. Close the session window and reopen it after editing a PC. Defaults in Settings affect new PCs.

One-way clipboard, selected-folder and read-only sharing, camera redirection, remote DPI optimization and session-only mouse swapping are unavailable. Cloud workspaces and published apps are deferred.

## Personalize the library

In **Settings → Personalization**, choose the view, card size, grouping and Light, Dark or System appearance. Turn on **Quick Launcher** to keep the app in the Windows tray. Closing the library then hides it and leaves sessions open. Use **Exit SessionDock** to disconnect and quit.

In **Settings → Keyboard → Quick Launcher shortcut**, select a preset to bring the library forward from another app while SessionDock is running. Choose another preset if Windows reports a conflict, or **None** to release the shortcut. Inside Settings, **Alt+Left** and **Alt+Right** move through pages you visited.

**Save last-session previews** is off by default. When enabled, a small image of the remote desktop may be saved when the session ends. It can contain private content. Check the timestamp and **Connection details** for capture status. A minimized or blank desktop can leave the previous preview in place. SessionDock skips capture when using all monitors or **Use different credentials**.

Windows encrypts saved images for your account. Changing a destination or account clears affected images before saving. If saving fails, the preview may already have been removed. Turning the setting off stops capture and hides existing images. **Clear previews** also erases the images and turns capture off.

## Back up, import and remove

**Settings → General → Back up database** saves a copy of the library. Database backups and profile exports include sensitive names and addresses. Keep them private. Passwords and preview images stay separate.

- **Add → Import RDP file** opens a review before saving. Review requested devices. Importing does not connect automatically or run commands from a file.
- **Export application profiles** writes a JSON file. **Import application profiles** replaces the library and settings after creating a backup. Close all session windows first. Review redirection choices. Import clears previews and requires passwords to be entered again.
- Choose **Settings → General → Restore backup** to review a trusted SessionDock database backup. Select a standalone backup made by the app, up to 32 MiB with up to 8 MiB of profile data. The current database format is required. Close all sessions. Compare the listed PCs, gateway routes and sharing requests. Leave sharing unchecked unless you want the listed features.
- **Back up and replace library** saves your current database in `%LOCALAPPDATA%\SessionDock\backups`, then replaces the library. If you cancel before confirming, your current library stays unchanged. After a restore, re-enter saved passwords. Old vault entries are left alone. Tray mode, previews, shortcut registration and startup version checks reset to off.
- To uninstall, exit SessionDock and use **Windows Settings → Apps → Installed apps → SessionDock Preview → Uninstall**. The library, backups, previews and saved passwords remain for reinstall. If you want to clear previews or remove saved credentials, do so in SessionDock before uninstalling.

[Try the quick checks](TESTING-FOR-FRIENDS.md) · [See testing results and limits](VERIFICATION.md)
