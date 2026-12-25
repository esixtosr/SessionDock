# Integrated Windows RDP engine

## Verification status

Preview 6 uses the installed Microsoft Remote Desktop control. A tester reported successful Interactive sign-in, multiple sessions, normal disconnects and last-session images on two PCs in earlier builds. Automated Windows probes exercise controls and synthetic data without making an RDP connection. [Verification](VERIFICATION.md) separates these results from the remaining real-host checks, including reconnect, credential recovery and multiple monitors.

The [Windows monitor setting](https://learn.microsoft.com/en-us/windows/win32/termserv/imsrdpclientnonscriptable5-usemultimon) and [launcher registration](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerhotkey) are opt-in. Check their behavior on the target desktop.

The integrated `AxHost` hosts `MsRdpClient10NotSafeForScripting` in a dedicated session window. The user opens a saved PC to initiate a connection. The WPF toolbar sits outside `WindowsFormsHost` to avoid covering the native child. The optional application update check uses GitHub Releases independently of RDP.

## Interop and activation

`RdpSessionControl` is a small authored AxHost wrapper using documented IDispatch properties/methods and an explicitly attributed IDispatch event sink. It avoids hand-authored non-scriptable vtable layouts. Its class ID is `A0C63C30-F08D-4AB4-907C-34905D770C7D`; its event interface IID is `336D5562-EFA8-482E-8CB3-C5C0FC7A7DB6`. Both are documented by Microsoft. This design allows cross-compilation without redistributing unexplained interop DLLs.

On Windows, `scripts/Generate-Interop.ps1` reads the installed, signed `%WINDIR%\System32\mstscax.dll` with the Windows SDK tools `tlbimp.exe` and `aximp.exe`. The script generates interop assemblies, source and a provenance manifest and checks event identifiers and signatures. The app loads the generated `Interop.MSTSCLib.dll` for the authentication dialog parent, connection bar and multi-monitor setting. If native full-screen support is unavailable, ordinary single-screen connections can still use the resizable window. Requests for all monitors require the wrapper and two displays.

Run from a 64-bit Windows PowerShell 5.1 terminal with the Visual Studio .NET desktop workload and .NET Framework SDK tools installed:

```powershell
.\scripts\Generate-Interop.ps1
.\scripts\Test-Engine.ps1
```

The WPF host probe adds and detaches three fresh ActiveX controls in sequence, without connecting. Full-screen events distinguish a [container request](https://learn.microsoft.com/en-us/windows/win32/termserv/imstscadvancedsettings-containerhandledfullscreen) from a confirmed transition. Keyboard behavior still needs a live host.

The standalone probe creates two independent controls and disposes them on the STA. It applies the actual preconnection property mapping using synthetic `.invalid` host names, plus nonempty synthetic and empty password setters, and fails if a required setter is rejected. It never calls Connect. Its report lists property names and HRESULTs, never assigned values. Accepted setters do not prove remote effects. Its `artifacts/verification/engine-capabilities.json` report contains OS/control versions and explicit untested capabilities, with no endpoint or account values. It makes no network connection and requires no test host. The same explicit probe also writes one randomly identified app-owned Credential Manager item, verifies a protected-secret round trip without printing the value, deletes it in `finally`, and verifies that it is absent. It does not touch other saved credentials. Test the installed package separately. The application requires the Client10 control/security members; it selects the newest available advanced/secured/transport interface and aborts if a requested mapping is unavailable. It does not downgrade to an older control or ignore failed settings.

## Connection lifecycle and credentials

`Connect(profile, credentials, gateway, gatewayCredentials)` must execute after the WPF WindowsFormsHost is loaded and initialized. All calls and disposal require its creating STA/UI thread. `Connect` is a native asynchronous connection initiation, so the library remains usable; the native control owns protocol work and authentication prompts.

`OnConnecting` reports Connecting. `OnConnected` reports Authenticating, **not Connected**. Only `OnLoginComplete` reports a newly authenticated Connected session. `OnAutoReconnected` restores Connected only if this control previously observed login completion. Closing the window disconnects and disposes the client; it does not request remote sign-out.

Automatic reconnect requires a previously logged-on session and is limited to three native attempts. Deliberate disconnect, authentication errors, certificate/security interaction, and fatal errors stop retrying. The reconnect callback explicitly returns the native stop value when retry is forbidden. No application-level credential retry loop exists. Documented disconnect/extended codes map to specific DNS, network, certificate, credential, account, delegation, and licensing messages. Unknown codes stay explicit; no raw COM/server text, host, account, or password is included. Specific DNS/gateway/certificate diagnosis still requires Windows acceptance evidence.

**Retry** uses the saved PC settings. **Use different credentials** opens a one-time destination prompt from the idle PC menu or recovery window. It leaves the saved account and separate RD Gateway sign-in settings intact. Before starting the native control, SessionDock rechecks the PC and gateway against the current library. Changes to the destination, credential reference, certificate policy, admin mode or gateway route require reopening the PC. Cancelling a prompt returns to the recovery screen. A fresh control is created for each manual retry.

Destination and gateway credentials are separate `SessionCredentials` instances. Passwords never enter the mapping list or process arguments. The password bridge loads Windows’ installed `mstscax.dll` type library without registration. It resolves `IMsTscNonScriptable.ClearTextPassword` and `IMsRdpClientTransportSettings2.GatewayPassword`, validates the interface IID, native HRESULT return, one input BSTR, calling convention, and vtable offset, then queries that exact interface. It passes a temporary BSTR made from `SecureString` directly to the native setter and zero-frees that BSTR in `finally`, without making an immutable managed password string. Offsets come from the installed type library, never a guessed layout or a supplied JSON file. CI independently records the generated interop setter signatures and slots. Unknown signatures fail closed. The control necessarily holds authentication material; SessionDock cannot promise that every native in-memory copy stays encrypted. Password properties are cleared on failure/disconnect/disposal. The caller must dispose credential objects after `Connect` returns.

Strict defaults to AuthenticationLevel=1; optional per-PC Interactive uses level 2 and delegates security decisions to Windows. CredSSP remains enabled. Required setter failure aborts before Connect. Warning display stops retries; dismissal never establishes success. The unused public-key callback still rejects unexpected requests. See [certificate authentication](CERTIFICATE-AUTHENTICATION.md).

## Current mapping and limitations

The client can request these settings. Each effective result depends on the Windows client, remote host and policy. Verify them on an authorized host.

| Feature | Backend request | Status / acceptance still needed |
|---|---|---|
| Integrated session | Native Connect/Disconnect; event connection point | Earlier tester reported login and multiple sessions. Repeat with this build. |
| Host and port | Server, advanced RDPPort | Conditional; DNS, IPv4, bracketed-input IPv6, non-default port |
| Admin mode | ConnectToAdministerServer | Conditional; does not grant privileges |
| Automatic reconnect | EnableAutoReconnect / reconnect event stop value | Conditional; eligible network loss and every cancellation path |
| Fixed/automatic dimensions | DesktopWidth/DesktopHeight, 200–8192 limit | Conditional; actual negotiated size |
| Fit image to window | SmartSizing | Conditional; separate from remote-resolution changes |
| Dynamic resolution | UpdateSessionDisplaySettings after 300 ms debounce | Conditional; failing request keeps existing session, disables future resize requests and reports fallback |
| Color quality | ColorDepth 16/24/32 | Conditional; actual host result may differ |
| Clipboard | RedirectClipboard boolean | Conditional; separately test both directions and Disabled |
| Printers/smart cards | RedirectPrinters / RedirectSmartCards | Conditional; device + host policy tests |
| Microphone | AudioCaptureRedirectionMode | Conditional; host recording test |
| Sound | AdvancedSettings.AudioRedirectionMode 0/1/2 | Conditional; local/remote/off test |
| Keyboard combinations | SecuredSettings.KeyboardHookMode 0/1/2 | Conditional; local, focused remote, full screen; normal Ctrl keys are not intercepted |
| Gateway | Transport GatewayHostname/UsageMethod/ProfileUsageMethod/CredsSource and separate credentials | Conditional; authorized RD Gateway, failed auth, proxy behavior |
| Gateway bypass | UsageMethod 2 | Native direct-first then gateway behavior; not a private-address heuristic |
| Full screen | Native FullScreen, generated ConnectionBarText, and container-handled full-screen events | Conditional; Ctrl+Alt+Break exit, focus-release shortcuts, DPI |
| Remote security screen | Native focused-session Ctrl+Alt+End | Conditional manual shortcut; toolbar key injection unavailable |
| Exact folders/read-only | No mapping; request rejected | Unavailable; RedirectDrives remains false; no scope expansion |
| One-way clipboard | No automatic-direction mapping | Unavailable; boolean is not one-way policy |
| Multiple monitors | IMsRdpClientNonScriptable5.UseMultimon, native full screen, no fixed dimensions, fit or dynamic resize | Preview. Verify the negotiated layout, monitor changes and exit on two physical displays. |
| Remote high DPI | No proven scale-factor negotiation | Unavailable; local application DPI scaling is separate |
| Camera / arbitrary USB | No mapping | Unavailable; device, POS-device, drive and port sharing disabled |
| Per-session mouse swap | No mapping | Unavailable; never calls global SwapMouseButton |
| Last-session images | Optional compositor crop with native redraw fallback | Earlier tester confirmed images for two PCs. Retest lock and minimize, and confirm no new captures with alternate credentials or all monitors. |
| UDP/proxy/interpolation preferences | No proven per-control mapping yet | Unavailable; do not advertise saved preferences as effective |
| Cloud/RemoteApps/Teams/Shortpath | No backend integration | Deferred |

## Windows release gate

Record client Windows build, x64, control file version, host OS/build, installation type, requested options, observed effect, and result for each row. Do not put addresses, usernames, credential prompts, or secrets in shared evidence.

1. Generate wrappers and run the activation probe both unpackaged and after installation.
2. Create an authorized Windows 11 Pro/Enterprise or Server 2022/2025 host with trusted RDP certificate. Save a PC and connect with prompted credentials, then saved Credential Manager credentials. Record OnLoginComplete. Test input and reconnect after opening another session.
3. Open two different sessions, focus each, resize, exit full screen using only keyboard, disconnect one, keep the other responsive, close both, reopen, and verify no sign-out request was sent.
4. Use wrong credentials once, cancel authentication, reject an untrusted/changed certificate, interrupt/recover networking, and deliberately disconnect during reconnect. Confirm no repeated credential attempts or resurrection after close.
5. Test dynamic-size success and rejection fallback, 100/150/200% DPI, monitor changes, each sound mode, clipboard in each direction and Disabled, printer/smart-card/microphone policies.
6. Test an authorized RD Gateway with separate credentials, failure, direct-first bypass, and any proxy requirements. Verify direct connections never silently use a saved gateway after changing the profile.
7. Try an alternate account once, then verify Retry returns to the saved account. Check that previews are skipped during this attempt. Repeat the preview check with all monitors enabled and verify the native full-screen exit path.

## Primary documentation

- [Microsoft RDP Client10 class/interface and CLSIDs](https://learn.microsoft.com/en-us/windows/win32/termserv/imsrdpclient10)
- [Microsoft event DISPIDs and connection points](https://learn.microsoft.com/en-us/windows/win32/termserv/imstscaxevents-interface)
- [OnLoginComplete](https://learn.microsoft.com/en-us/windows/win32/termserv/imstscaxevents-onlogincomplete)
- [Automatic reconnect callback and stop values](https://learn.microsoft.com/en-us/windows/win32/termserv/-imstscaxevents--onautoreconnecting)
- [Logon-error codes, including non-error arbitration](https://learn.microsoft.com/en-us/windows/win32/termserv/imstscaxevents-onlogonerror)
- [AuthenticationLevel](https://learn.microsoft.com/en-us/windows/win32/termserv/imsrdpclientadvancedsettings4-authenticationlevel)
- [CredSSP](https://learn.microsoft.com/en-us/windows/win32/termserv/imsrdpclientadvancedsettings6-enablecredsspsupport)
- [Gateway usage and bypass](https://learn.microsoft.com/en-us/windows/win32/termserv/imsrdpclienttransportsettings-gatewayusagemethod)
- [Gateway credential source](https://learn.microsoft.com/en-us/windows/win32/termserv/imsrdpclienttransportsettings-gatewaycredssource)
- [Dynamic display request](https://learn.microsoft.com/en-us/previous-versions/windows/desktop/legacy/mt703457(v=vs.85))
- [Container-handled full screen](https://learn.microsoft.com/en-us/windows/win32/termserv/imstscadvancedsettings-containerhandledfullscreen)
- [Required ConnectionBarText before FullScreen](https://learn.microsoft.com/en-us/windows/win32/termserv/imsrdpclient-fullscreen)
- [Documented disconnect reasons](https://learn.microsoft.com/en-us/windows/win32/termserv/imstscaxevents-ondisconnected)
- [Extended disconnect reasons](https://learn.microsoft.com/en-us/windows/win32/termserv/extendeddisconnectreasoncode)
- [WPF ActiveX hosting](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/walkthrough-hosting-an-activex-control-in-wpf)

- [Native desktop password setter](https://learn.microsoft.com/en-us/windows/win32/termserv/imstscnonscriptable-cleartextpassword)
- [Native gateway password setter](https://learn.microsoft.com/en-us/windows/win32/termserv/imsrdpclienttransportsettings2-gatewaypassword)
- [Native dual-interface type description](https://learn.microsoft.com/en-us/windows/win32/api/oaidl/nf-oaidl-itypeinfo-getreftypeofimpltype)
- [Native function signature and vtable offset metadata](https://learn.microsoft.com/en-us/windows/win32/api/oaidl/ns-oaidl-funcdesc)

## Optional last-session previews

WindowPreviewCapture uses [Windows Graphics Capture](https://learn.microsoft.com/en-us/windows/apps/develop/media-authoring-processing/screen-capture) with [CreateForWindow](https://learn.microsoft.com/en-us/windows/win32/api/windows.graphics.capture.interop/nf-windows-graphics-capture-interop-igraphicscaptureiteminterop-createforwindow) for the current process's top-level session HWND. The latest compositor frame is cropped to its native remote-control client rectangle. Dimensions must match known DWM/GetWindowRect bounds; changing or ambiguous geometry is discarded. No monitor capture or screen-pixel fallback is used. Cursor capture is off; the Windows capture indicator stays enabled. Native client-only PrintWindow remains a fallback. The first implementation's PrintWindow-only path produced no usable preview on the user's real RDP sessions; synthetic GDI rendering had not demonstrated that behavior.

The compositor frame pool is free-threaded and retains only one latest frame. A five-second UI timer asynchronously copies a sample after native login and explicit opt-in. Sessions using different credentials or all monitors skip capture. Saving also requires that the destination still matches the library. Disabling, clearing, disconnecting or closing disposes capture and invalidates pending copies; a stale asynchronous result cannot repopulate the cache. Minimized/hidden/foreign-process targets and unknown crop geometry are rejected. On an accepted close or disconnect, the latest usable sample is saved; an unexpected loss retains the last sample rather than capturing the native disconnected screen. With no sample, a final native redraw may be attempted. No authenticated session means no new image. Connection details exposes capture status and failure HRESULTs without image or account data.

The Windows app targets `net10.0-windows10.0.19041.0` for Windows SDK projections. The client test target is Windows 11 x64. The [app project](../src/SessionDock.App/SessionDock.App.csproj) pins the bundled .NET and Windows Desktop runtimes separately.

Images are reduced to at most 480×300, constrained to 1 MiB, and stored atomically in per-profile GUID-named files protected using [CryptProtectData](https://learn.microsoft.com/en-us/windows/win32/api/dpapi/nf-dpapi-cryptprotectdata), without LOCAL_MACHINE and with UI forbidden. Timestamps are inside the encrypted payload. The cache is independent of SQLite and profile export; no screenshot leaves the computer. Other software running as the same Windows account can decrypt DPAPI data. Clear disables capture before notifying open sessions and deleting files, preventing buffered images from reappearing. No plaintext temporary image file is written.
