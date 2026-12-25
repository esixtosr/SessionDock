# MSIX packaging

The public preview uses the ZIP and per-user installer. Windows CI separately runs `scripts/Test-Msix.ps1` on a fresh published app. It stages the same manifest and artwork, resolves the executable name, uses the [Windows SDK packaging tool](https://learn.microsoft.com/en-us/windows/msix/package/create-app-package-with-makeappx-tool) to pack and unpack the app and checks the manifest identity, executable and every staged payload file. The unsigned test package is discarded. This checks the package layout only.

The Visual Studio project is a separate build route, outside `SessionDock.slnx`. Check the generated files and test a signed deployment before shipping any MSIX. Keep the manifest version in sync with the app version. Preview 6 uses package version `0.1.0.6`.

Run `scripts/Package-Msix.ps1` on Windows with Visual Studio, .NET desktop development, Windows Application Packaging Project support and Windows SDK 10.0.26100.0. The default package is **unsigned**. `CN=SessionDock-Development` is a development publisher identity, not a trusted production certificate.

For a distributable package, configure the real publisher and an external signing certificate in your Windows release environment. Never commit a private signing key. No script here imports a certificate into trust stores. Test-signed and production-signed packages must be described accurately.

Validate: installed launch, RDP ActiveX activation, app-owned Credential Manager write/read/delete, real RDP logon, settings retention after upgrade, expected app-data behavior and uninstall. An unpackaged cross-build does not establish installed-package behavior.

The package's `MaxVersionTested` is a manifest configuration value, **not evidence of a performed test**; record the actual Windows build in the acceptance report.
