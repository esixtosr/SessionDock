# Capability and proof matrix

This matrix describes the Preview 6 source. **Conditional** features depend on Windows, hardware, host policy or further testing. **Unavailable** features are disabled or absent. **Deferred** features are outside the PC release.

Tester reports refer to earlier builds. Automated Preview 6 results are listed by build in the verification report. Consult [Verification](VERIFICATION.md) for test scope and the remaining Windows checks. A local control accepting a setting only shows that the request reached the client.

| Feature | Status | Entry point / implementation | Observed result |
|---|---|---|---|
| Offline endpoint validation | Supported (portable) | EndpointParser, ProfileValidator | Automated tests on macOS and Windows CI |
| Persistence and reference integrity | Supported (portable) | Microsoft.Data.Sqlite, transactions, migrations | Restart/backup/migration/FK tests on macOS and Windows CI |
| Native WPF library/settings | Conditional | Keyboard navigation, filtered grid and list, settings and About | Preview 6 save, cancel, restart, settings, search and list checks passed. Test selection, focus restoration and scaling. |
| Integrated RDP logon | Conditional | AxHost and MsTscAx, successful logon event | A tester reported real Interactive logins. Verify prompted and saved login on the installed build. |
| Multiple sessions | Conditional | Independent control per session window | A tester reported multiple sessions and normal disconnect behavior. Verify interruption and cancellation. |
| Backup review | Supported with limits | Standalone schema 2 database up to 32 MiB, reviewed profile data up to 8 MiB | Read-only review, malformed backup rejection and fresh credential references tested. Review the Windows dialog with disposable user data. |
| Protected password storage | Conditional | Windows Credential Manager and per-profile references | Temporary vault read/write/delete passed. Check the installed credential editor and remote sign-in. |
| One-time sign-in | Conditional | Use different credentials, then Retry with original settings | Canceled prompts and retry passed on hosted Windows. Check unchanged saved password and independent gateway credentials. |
| Certificate/NLA protection | Conditional | Strict by default, optional Interactive, CredSSP enabled | Earlier probes exercised both levels. No warning appeared in the reported test. Verify actual rejection and cancellation. |
| Automatic reconnect | Conditional | EnableAutoReconnect, OnAutoReconnecting | Mapping/state tests and preconnection setters passed; remote interruption and cancellation untested |
| Admin session | Conditional | ConnectToAdministerServer | Native setter accepted; no privilege escalation implied; remote effect untested |
| Fixed resolution / image scaling | Conditional | DesktopWidth/Height, SmartSizing | Mapping tests and native setters passed; remote effect untested |
| Dynamic resize | Conditional | UpdateSessionDisplaySettings, debounce | Failure retains session; host response untested |
| Full screen / connection bar | Conditional | FullScreen and container layout; generated non-scriptable interop where required | Windows wrapper generation/event ABI and connection-bar setup passed; native full-screen/focus/keyboard behavior untested |
| Windows/Alt key routing | Conditional | KeyboardHookMode | Mapping tests and native setter passed; input behavior untested |
| Ctrl+Alt+Delete button injection | Unavailable | Native Ctrl+Alt+End instruction provided | No injected key claim |
| RD Gateway and bypass | Conditional | TransportSettings, GatewayHostname/UsageMethod/CredsSource | Gateway options and nonempty/clear password setters passed; real gateway/HTTPS/proxy/auth tests remain required |
| Clipboard disabled/bidirectional | Conditional | RedirectClipboard | Native setter accepted; both remote directions untested |
| One-way clipboard | Unavailable | IMsRdpClipboard investigation pending | Usual flag does not prove enforceable one-way behavior |
| Local/remote/off sound | Conditional | AudioRedirectionMode | Native setter accepted; remote audio untested |
| Microphone / printers / smart cards | Conditional | AudioCaptureRedirectionMode, RedirectPrinters/SmartCards | Native setters accepted; remote policy/device tests needed |
| Cameras | Unavailable | Disabled capability | No camera device exposed intentionally |
| Selected folders / read-only | Unavailable | No folder backend; drive redirection forced off | No broader drive access substituted |
| Session mouse swap | Unavailable | No global SwapMouseButton call | Session-local mechanism still needed |
| Multiple monitors | Conditional, preview | Native UseMultimon request and full screen, two displays required | Preview 6 native setting accepted on and off. Verify layout, keyboard return and failure handling on real monitors. |
| Remote DPI | Unavailable | No remote scale-factor negotiation | Test local Windows scaling separately. |
| Last-session images | Conditional, opt-in | Cropped app-window capture, protected local cache and visible-card loading | A tester confirmed two PCs, restart and clear. Test lock and minimize. Capture skips all-monitor and alternate-credential sessions. |
| Tray launcher | Conditional | Native NotifyIcon | Source compiled; tray/exit test needed |
| Quick Launcher shortcut | Conditional, opt-in | Windows RegisterHotKey with conflict checks | Preview 6 registration, competing registration and release passed. Verify activation from the tray and handling of pre-existing conflicts. |
| Start with Windows | Unavailable | Manual launch only | No startup registration. |
| Theme, high contrast and accessibility | Conditional | Native system resources, semantic labels | Limited UIA and settings readability checks passed; accessibility, high contrast and DPI acceptance outstanding |
| HTTP proxy / UDP override / interpolation | Unavailable | Uses installed control behavior; no override claimed | Disabled controls explain limitation |
| Notifications | Conditional | Local failures, tips and dismissible notices | Verify visibility and dismissal. |
| Update checks | Conditional, opt-in at startup | About can check GitHub Releases manually. Updates require the user to install the ZIP. | Verify a newer Windows download and offline behavior. |
| RDP/app-profile import/export | Supported (portable) | Strict typed allowlists, review, remapped secret references | Automated logic/security tests passed on macOS and Windows CI |
| Per-user installation and upgrade | Conditional | File verification, staging, shortcut and registration rollback | Preview 6 fresh install, repair, Preview 2 upgrade, rollback and removal passed on hosted Windows. Existing user data needs a Windows 11 test. |
| MSIX | Conditional | Visual Studio project and SDK layout check | Preview 6 SDK pack and unpack passed. Signing, Visual Studio packaging and installed behavior are unverified. |
| AVD/Windows 365/workspaces/RemoteApps/Teams | Deferred | Apps explanation only | No cloud resources or auth integration |

## Required evidence fields for each Windows check

Record: client Windows edition/build/architecture; .NET runtime; `MsTscAx.dll` file and control versions; package kind and version; host Windows edition/build; documented API; requested setting; observed remote result; date; pass/fail/blocker. Use host aliases in reports. Do not include passwords, tokens, full credential records or remote desktop captures with private content.

## Primary technical references

- [RDP control interfaces](https://learn.microsoft.com/en-us/windows/win32/termserv/remote-desktop-web-connection-reference)
- [Successful logon event](https://learn.microsoft.com/en-us/windows/win32/termserv/imstscaxevents-onlogincomplete)
- [Credential Manager read operation](https://learn.microsoft.com/en-us/windows/win32/api/wincred/nf-wincred-credreadw)
- [SQLite provider](https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/)
- [Windows Application Packaging Project](https://learn.microsoft.com/en-us/windows/msix/desktop/vs-package-overview)

Documentation establishes APIs, not results on the user's machine. Engine notes list additional API references and implementation constraints.
