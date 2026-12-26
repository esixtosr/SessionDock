# SessionDock verification

## Preview 6

[Windows run for the app at `f8cd07e`](https://github.com/esixtosr/SessionDock/actions/runs/51867361970) passed. The source and binaries from this run were checked together. The release tag repeats these checks and its results are linked in [the download notes](https://github.com/esixtosr/SessionDock/releases/tag/v0.1.0-preview.6).

| Area | Confirmed on the Windows x64 runner |
|---|---|
| Library, import, storage and settings | 150 automated tests passed. No tests skipped. |
| Published and installed app | 18 checks passed on each copy. New coverage includes canceling an empty credential editor and saving, reopening and inspecting a fictional gateway without contacting it. |
| Native RDP | Three successive controls activated and detached inside a single WPF host. Two independent WinForms controls activated. All 34 local option operations passed, including enabling and disabling multi-monitor mode. No remote sign-in. |
| Privacy | Temporary Windows Credential Manager round trip and deletion, synthetic preview capture and protected local cache checks passed. |
| Large library | Seven checks passed with 1,000 test PCs. The test counted all rows and filtered to the last PC. It checked the first visible cards after switching views, without measuring scrolling through every card. |
| Setup and downloads | 12 installer checks passed, including repair, published Preview 2 upgrade and rollback. The Windows SDK validated a 495-file unsigned MSIX layout. The Windows ZIP passed 516 payload file checks. |

### Development runs

The [Windows build at `73caf70`](https://github.com/esixtosr/SessionDock/actions/runs/51866801292) passed **150 logic and storage tests** including five more RDP import cases. Windows SDK 10.0.26100.0 packed and unpacked an unsigned MSIX layout of 495 files. A separate check of that build's Windows ZIP verified 516 manifest hashes, the x64 executable, bundled .NET 10.0.16 runtimes and the source commit. Signing and MSIX deployment remain untested.

[Windows validation of Preview 6 commit `366f85a`](https://github.com/esixtosr/SessionDock/actions/runs/51866365215) passed on a hosted Windows x64 runner, build 26100. It recorded **145 logic and storage tests**, **16 UI checks each** on the published and installed copies, **12 installation checks**, **7 large-library checks** and **34 native option operations**. Both RDP controls activated. The temporary vault item round trip and removal, synthetic capture and Windows compositor checks passed. The installer ran the real Preview 2 download with a disposable library. The UI test canceled the credential prompts before connecting. No live login was attempted.

[Library](images/library.png), [list](images/list.png) and [PC editor](images/editor.png) images were captured from that build using fictional entries. Later changes added RDP import validation, Windows SDK packaging checks and a WPF control replacement test. See the [numbered download](https://github.com/esixtosr/SessionDock/releases/tag/v0.1.0-preview.6) for its exact results and final test run.

The checks below describe what the [Windows workflow](https://github.com/esixtosr/SessionDock/actions/workflows/windows.yml) is set up to test. For a download, use the run for its exact tag and the checksums on its [release page](https://github.com/esixtosr/SessionDock/releases). An earlier build's results apply only to that build.

| Automated check | What to look for |
|---|---|
| Build and package | Locked dependencies, Windows-generated RDP wrapper, Release build, self-contained x64 app and source archive matching the same version and commit |
| Logic and storage | Endpoint validation, SQLite restart and backup, safe import and export, credential references, reconnect decisions, changed destinations, display options and update selection |
| MSIX layout | Pack and unpack the app with the Windows SDK. Check file hashes and executable path. This does not sign or install the MSIX. |
| Native Windows controls | Repeated WPF control replacement, two independent WinForms controls, event signatures, option requests including multi-monitor mode, password handoff, temporary app-owned Credential Manager entry and cleanup |
| App and installed copy | Cancel and save PC drafts, restart, search and clear, grid/list consistency, settings navigation, appearance, version and preview controls |
| Large library | Use 1,000 synthetic PCs. Confirm list count, switch views, filter to one result and clear search. |
| Sign-in recovery | Cancel the initial prompt, choose different credentials and cancel again, then retry the original prompt. No password is entered and no remote PC is contacted. |
| Setup and upgrade | Install the extracted package. On a disposable runner, verify the published Preview 2 archive, run it to create a fresh library, test running-app refusal, damaged files and rollback, then upgrade. Check the database, stale files, installed version, shortcut, repair after a missing executable and uninstall. |

The workflow's **Windows-verification** artifact contains test results, interop metadata, native probe results, UI and installation reports, and any screenshots permitted by the isolated capture checks. **SessionDock-release-files** contains the packages and checksums. A hosted runner can exercise Windows controls and a disposable database. Testing an existing personal library, vault entries, policy and remote session behavior requires a separate Windows 11 test.

## What testers reported on earlier builds

- A tester reported real RDP logins using **Interactive** certificate handling, multiple sessions, normal controls, correct disconnect behavior and persistence after restart. No certificate warning appeared, so this report does not cover cancellation of a real warning.
- The first preview renderer produced blank images in that setup even though the synthetic graphics test passed. After the Windows compositor fix, the tester confirmed last-session images for two PCs, persistence after restart and clearing the images.

These reports cover one setup. Repeat the [short tester guide](TESTING-FOR-FRIENDS.md) with the version shown in **Settings → About**. Use the [Windows acceptance checklist](WINDOWS-ACCEPTANCE.md) for a more thorough review.

## What still needs hands-on testing

1. Sign in to an authorized PC with prompted, saved and one-time credentials. Check that a one-time attempt leaves the saved account and RD Gateway choice intact. Test certificate rejection and cancellation separately.
2. Keep two sessions open. Interrupt one connection, cancel an automatic retry, then try sleep and resume. Check that an intentional disconnect stays disconnected and the other session remains usable.
3. Exercise full-screen entry and exit, scaling, resizing and keyboard routing. Try all-monitor mode with two physical displays. Check clipboard in both directions, audio, devices and RD Gateway with a host that permits each feature.
4. Test the tray, launcher shortcut conflicts, update notices, Narrator, high contrast, keyboard-only navigation and 100%, 150% and 200% display scaling. Check large libraries and preview behavior while obscured, minimized and locked.
5. Verify the backup and restore dialogs with test data. Verify a Windows 11 upgrade with backed-up test profiles and app-owned saved credentials. Confirm installation, restart and removal preserve the expected data. The preview is unsigned. MSIX deployment and signing remain open.

Use aliases and error codes when reporting results. Keep account names, host addresses, passwords and private desktop content out of public issues. See the [capability matrix](CAPABILITIES.md) for unavailable features and the [reference inventory](SCREENSHOT-MATRIX.md) for the 19 image comparisons still pending.

## Earlier automated evidence

| Build | Recorded results |
|---|---|
| [Windows baseline](https://github.com/esixtosr/SessionDock/actions/runs/38840477301), commit `8a1f7c9` | Windows Server build 26100, control 10.0.26100. 101 portable tests, 31 native option operations, two control activations, temporary vault round trip, cleanup, four UI checks each on the published and installed copies, and seven fresh install/uninstall checks passed. |
| [Preview 2](https://github.com/esixtosr/SessionDock/releases/tag/v0.1.0-preview.2), [tagged Windows run](https://github.com/esixtosr/SessionDock/actions/runs/38841364194) | The public ZIPs and checksums were verified against the tested build. The automated probes did not attempt RDP logon. |
| Certificate and capture changes | A local Windows build 26200 probe accepted 32 option operations. Synthetic capture tests covered cropping, overlap, minimized-window rejection, protected cache reload, deletion and invalid-image fallback. |
| [Preview 5 source](https://github.com/esixtosr/SessionDock/actions/runs/38864137072), commit `46c625b` | The Windows workflow passed. The separate local record reports 112 portable tests and eight UI checks, including appearance and opt-in preview settings. |

The [earlier detailed report](https://github.com/esixtosr/SessionDock/blob/46c625b2eb920d161316eac2258a20b3b92a4fc8/docs/VERIFICATION.md) preserves the original build history, limitations and evidence for those revisions.
