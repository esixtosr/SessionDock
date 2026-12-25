# Try SessionDock in five minutes

Use a Windows 11 x64 PC. For a real connection, you also need a computer you have permission to use that already accepts Remote Desktop connections. Connect to your usual VPN first if needed.

## Start here

1. Open [GitHub Releases](https://github.com/esixtosr/SessionDock/releases) and expand **Assets** under Preview 6. Download **SessionDock-v0.1.0-preview.6-win-x64.zip**. The source files are for developers.
2. Right-click the ZIP, choose **Extract All** into a new folder and open **SessionDock.exe**. Keep the folder together. No installation is required. The preview is unsigned. If Windows blocks it, record the message and leave your security settings in place.
3. Choose **Add → Add PC**, enter your remote computer's name and give it a friendly label. Leave **Credentials** on **Ask when required**. Choose **Save**, then **Exit SessionDock**. Reopen it and find the saved card. If you have no remote computer available, you can use `test.invalid` for this offline step and stop here.
4. Double-click your own PC's card. Enter your usual remote account details in the app. Check that you see **Connected**, can type into Notepad on the remote PC and can move its window. If you see an unexpected certificate warning, cancel and check with the person who manages the PC.
5. Choose **Disconnect**. Check that the app stays disconnected until you select **Retry**. Reconnect, then close the session when you're done.

## If you have another few minutes

- **Find a PC.** Press Ctrl+F, search for its friendly name and press Down. F2 should open the editor. Choose Cancel and check that nothing changed.
- **Try another sign-in.** On a disconnected PC, select **Use different credentials**. Cancel the prompt and check that you can still use the original saved account. You don't need to deliberately enter a wrong password.
- **Check the clipboard.** With **Both directions** enabled under **Devices & Audio**, copy a harmless sentence between local and remote Notepad in both directions. A remote policy may restrict copying.
- **Try a preview.** Show only harmless content. Enable **Settings → Personalization → Save last-session previews**. Connect normally in a window, use the desktop for a few seconds and disconnect. Check the saved image after restart. **Clear previews** removes all saved images and switches capture off.
- **Try an update.** If you have an older installation, back up your library first and follow the [update instructions](USER-GUIDE.md#install-or-update). Check your version in **Settings → About** and confirm your PCs and settings are still there.

## Send feedback

Choose **Settings → About → Send feedback** to open GitHub. You can [report a problem or test result](https://github.com/esixtosr/SessionDock/issues/new?template=bug_report.yml) or [suggest an improvement](https://github.com/esixtosr/SessionDock/issues/new?template=feature_request.yml). A short note about what felt awkward is helpful, even when everything worked.

Include your version from **Settings → About → Copy version details**, what you tried, what you expected and what happened. Include any error code. For example, “I saved Test PC and restarted. The card was there, but pressing Enter opened two windows.”

**GitHub issues are public.** Use labels like “Test PC” and leave out addresses, usernames, passwords, credential dialogs, profile files and private desktop content.

See the [user guide](USER-GUIDE.md) or [full Windows checklist](WINDOWS-ACCEPTANCE.md) for more detail.
