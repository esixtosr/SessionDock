#requires -Version 5.1
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$source = Join-Path $root 'artifacts\SessionDock-win-x64'
$kit = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin\10.0.26100.0\x64\makeappx.exe'
if (-not [IO.File]::Exists($kit)) { throw 'Install the x64 Windows SDK 10.0.26100.0 packaging tools.' }
$work = Join-Path $root ('artifacts\msix-test-' + [Guid]::NewGuid().ToString('N'))
$inputDir = Join-Path $work 'app'
$outputDir = Join-Path $work 'unpacked'
$package = Join-Path $work 'SessionDock.msix'
[void](New-Item -ItemType Directory -Path $inputDir)
try {
    # Build directly from the published files before any unpackaged setup scripts are added.
    Get-ChildItem -LiteralPath $source | Where-Object { $_.Extension -notin @('.cmd', '.ps1', '.pdb', '.md', '.txt', '.sha256') -and $_.Name -notin @('docs','licenses','BUILD-INFO.json') } |
        Copy-Item -Destination $inputDir -Recurse
    Copy-Item -LiteralPath (Join-Path $root 'SessionDock.Package\Images') -Destination $inputDir -Recurse
    Copy-Item -LiteralPath (Join-Path $root 'licenses') -Destination $inputDir -Recurse
    Copy-Item -LiteralPath (Join-Path $root 'THIRD-PARTY-NOTICES.md') -Destination $inputDir
    [xml]$manifest = Get-Content -LiteralPath (Join-Path $root 'SessionDock.Package\Package.appxmanifest') -Raw
    $manifest.Package.Applications.Application.Executable = 'SessionDock.exe'
    $manifest.Save((Join-Path $inputDir 'AppxManifest.xml'))
    $version = ([Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $source 'SessionDock.dll')).ProductVersion -split '\+')[0]
    if ($manifest.Package.Identity.Version -ne ($version -replace '-preview\.', '.')) {
        throw 'Preview package version does not match the published application.'
    }
    & $kit pack /d $inputDir /p $package /o
    if ($LASTEXITCODE -ne 0) { throw 'The Windows SDK rejected the package.' }
    & $kit unpack /p $package /d $outputDir /o
    if ($LASTEXITCODE -ne 0) { throw 'The Windows SDK could not read the resulting package.' }
    $files = @(Get-ChildItem -LiteralPath $inputDir -Recurse -File)
    [xml]$packed = Get-Content -LiteralPath (Join-Path $outputDir 'AppxManifest.xml') -Raw
    if ($packed.Package.Identity.Version -ne $manifest.Package.Identity.Version -or
        $packed.Package.Identity.Name -ne $manifest.Package.Identity.Name -or
        $packed.Package.Applications.Application.Executable -ne 'SessionDock.exe') {
        throw 'The package manifest entry point or identity changed.'
    }
    foreach ($file in $files) {
        $relative = $file.FullName.Substring($inputDir.Length + 1)
        if ($relative -eq 'AppxManifest.xml') { continue } # XML compared by identity and entry point above
        $copy = Join-Path $outputDir $relative
        if ((Get-FileHash -LiteralPath $file.FullName).Hash -ne (Get-FileHash -LiteralPath $copy).Hash) {
            throw "Packaged file mismatch: $relative"
        }
    }
    foreach ($name in @('SessionDock.exe','SessionDock.dll','coreclr.dll','PresentationFramework.dll','Interop.MSTSCLib.dll','AppxManifest.xml')) {
        if (-not [IO.File]::Exists((Join-Path $outputDir $name))) { throw "Missing packaged component: $name" }
    }
    $report = [ordered]@{
        status = 'Passed'
        sdkVersion = '10.0.26100.0'
        appVersion = $version
        packageVersion = $manifest.Package.Identity.Version
        verifiedFiles = $files.Count
        signed = $false
        installed = $false
    }
    $reports = Join-Path $root 'artifacts\verification'
    [void](New-Item -ItemType Directory -Path $reports -Force)
    $report | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $reports 'msix-layout.json') -Encoding UTF8
    Write-Host "SDK pack, unpack and file verification passed for $($files.Count) files. No signing or installation performed."
} finally {
    Remove-Item -LiteralPath $work -Recurse -Force
}
