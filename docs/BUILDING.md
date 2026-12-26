# Build and verify SessionDock on Windows

For a ready-to-run copy, follow the [installation guide](USER-GUIDE.md#install-or-update). The instructions below are for contributors.

## Requirements

- Windows 11 x64 with an interactive desktop and 64-bit Windows PowerShell 5.1.
- The exact .NET SDK pinned in [global.json](../global.json). SDK roll-forward is disabled. The Windows runtime bundled with the application is pinned separately in [the app project](../src/SessionDock.App/SessionDock.App.csproj).
- Visual Studio with the .NET desktop workload and Windows/.NET Framework SDK tools providing `tlbimp.exe` and `aximp.exe`.
- Access to NuGet for initial restore. Use a clean Git checkout to prepare numbered packages.

## Build and start the app

From the repository root, double-click **Build-and-Test.cmd** or run the following in Windows PowerShell.

```powershell
.\scripts\Build-Windows.ps1
```

The script records the environment, restores locked dependencies, builds Release, runs portable tests, generates the RDP interop assemblies, exercises native controls and the credential vault, and publishes the self-contained app. Open `artifacts\SessionDock-win-x64\SessionDock.exe`. Keep the whole output folder together. It includes setup scripts, documentation and a per-file checksum list.

Use `-SkipInteropProbe` only when diagnosing build problems. It skips generation and the Windows engine and vault checks. Keep a record of any skipped checks.

## Run specific checks

The portable suite covers profile validation, SQLite storage, exchange formats, session logic and option mapping. Run these commands from the repository root.

```powershell
dotnet restore SessionDock.slnx --locked-mode
dotnet build SessionDock.slnx -c Release --no-restore
dotnet test tests/SessionDock.Tests/SessionDock.Tests.csproj -c Release --no-build --no-restore
```

Keep dependency lock files aligned with intentional package changes. Cross-compilation cannot verify Windows behavior.

On an interactive Windows desktop, these checks can also be run individually. Publish the application before the UI check.

```powershell
.\scripts\Generate-Interop.ps1
.\scripts\Test-Engine.ps1
.\scripts\Test-UI.ps1
```

| Check | What to inspect |
|---|---|
| Interop | The generator checks the installed Windows RDP control, creates wrappers under `artifacts/interop/` and validates type information. Use `-TlbImpPath` and `-AxImpPath` if the SDK tools are outside the search paths. |
| Engine | `artifacts/verification/engine-capabilities.json` records control activation, native option requests, cleanup, synthetic preview checks and a temporary app-owned Credential Manager item. The probe writes, reads and deletes that temporary item. |
| User interface | `artifacts/verification/ui-smoke.json` records work in an isolated temporary library, including PC creation, restart, settings navigation, appearance and preview controls. Use `-Executable` for another published copy or `-CaptureScreenshots` for synthetic UI captures. |

These automated checks do not sign in to a remote PC. A native control accepting an option leaves its remote effect unverified. Follow the [Windows acceptance checklist](WINDOWS-ACCEPTANCE.md) with authorized hosts for real credentials, interrupted connections, gateway behavior, device redirection, multiple displays and full screen. Record Windows 11, accessibility and display scaling results separately.

## Prepare the Windows ZIP

Use a clean working tree and a fresh publish folder. Confirm [Directory.Build.props](../Directory.Build.props) contains the intended version. After building, run the packaging script.

```powershell
.\scripts\Package-Preview.ps1
```

Packaging checks the DLL version and source commit against Git and the project version. It refreshes `FILES.sha256` in the app folder and produces a numbered Windows x64 ZIP, a separate source archive, `BUILD-INFO.json` and `SHA256SUMS.txt` under `artifacts/release/`. The Windows ZIP extracts directly to the app files. Checksums detect file changes. The preview is unsigned.

## Check installation and distribution

The [Windows workflow](../.github/workflows/windows.yml) pins each action to its upstream commit and checks the project version against release tags. It runs on a disposable GitHub-hosted Windows runner. It extracts the packaged ZIP, downloads the published Preview 2 fixture and checks its pinned SHA-256 before using it. The installer smoke test exercises real per-user installation paths. It refuses personal devices, self-hosted runners and existing installations or library directories. Leave those checks in place.

Run `.\scripts\Test-LargeLibrary.ps1` after the Release build and publish to exercise grid, list, search and clear with 1,000 fictional PCs in temporary storage. It does not sign in or start any sessions.

The installer test covers a fresh install, repair of a missing executable, refusal to replace a running app, a damaged download, rollback after a locked shortcut, and upgrade from Preview 2. It checks file hashes, stale-file exclusion, the Start shortcut, Installed Apps metadata, the installed UI, uninstall and retention of a fixture and a newly created Preview 2 database. Real account data, stored passwords and remote sessions require separate acceptance tests.

Read `install-smoke.json` and `installed-ui-smoke.json` in the **Windows-verification** artifact. Confirm the reported upgrade version and each result. Missing reports or skipped tests are open checks. Review paths and screenshots before sharing.

The workflow also prepares **SessionDock-release-files** and a numbered Windows artifact. Publishing to [GitHub Releases](https://github.com/esixtosr/SessionDock/releases) is a separate step. For a public preview, match the release tag, workflow commit and build metadata, download the public ZIP, compare its checksum with `SHA256SUMS.txt` and inspect the extracted app. See the [verification report](VERIFICATION.md) for recorded results.

## Optional MSIX work

On a fresh publish folder, run `.\scripts\Test-Msix.ps1` for an unsigned Windows SDK pack/unpack check. Review `msix-layout.json` in the verification artifact. No certificate is installed and the test package is discarded.

The [packaging project](../SessionDock.Package/README.md) requires Visual Studio's Windows Application Packaging Project support and Windows SDK 10.0.26100.0. Run `.\scripts\Package-Msix.ps1` for the unsigned packaging path. A production MSIX still requires separate signing, installation, activation, credential, upgrade and removal checks. Keep signing material outside the repository.
