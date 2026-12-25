#requires -Version 5.1
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') { throw 'This installer requires Windows.' }
if ($env:PROCESSOR_ARCHITECTURE -ne 'AMD64') { throw 'Use 64-bit Windows on an x64 PC for this preview.' }
. (Join-Path $PSScriptRoot 'Install-Files.ps1')
$source = [IO.Path]::GetFullPath($PSScriptRoot).TrimEnd('\')
if (($source + '\').StartsWith(($destination + '\'), [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Extract the new bundle to a separate folder before installing or upgrading.'
}
if (-not [IO.File]::Exists("$source\FILES.sha256")) { throw 'Extract the complete Windows ZIP before running Install.cmd.' }

$setupLock = Enter-SessionDockSetup
$id = [Guid]::NewGuid().ToString('N')
$staging = "$destination.staging-$id"
$previous = "$destination.previous-$id"
$newLink = "$shortcutPath.$id.lnk"
$oldLink = "$shortcutPath.$id.bak"
try {
    Assert-SessionDockInstall
    [void][IO.Directory]::CreateDirectory($staging)
    [IO.File]::Copy("$source\FILES.sha256", "$staging\FILES.sha256")
    [IO.File]::SetAttributes("$staging\FILES.sha256", [IO.FileAttributes]::Normal)
    $files = Read-SessionDockFiles $staging
    Write-Host 'Checking and preparing the Windows download...'
    foreach ($name in $files.Keys) {
        $target = Join-Path $staging $name
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
        [IO.File]::Copy((Join-Path $source $name), $target)
        # Read-only extraction media should not make installed files impossible to remove.
        [IO.File]::SetAttributes($target, [IO.FileAttributes]::Normal)
        if ((Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne $files[$name]) {
            throw "File verification failed for $name. Extract a fresh copy of the Windows ZIP."
        }
    }
    $version = ([Diagnostics.FileVersionInfo]::GetVersionInfo("$staging\SessionDock.dll").ProductVersion -split '\+')[0]
    if ($version -notmatch '^\d+\.\d+\.\d+(?:-[a-zA-Z0-9.]+)?$') { throw 'The bundle is missing a valid app version.' }
    Write-Host "Installing SessionDock $version..."
    $shell = New-Object -ComObject WScript.Shell
    $shortcut = $shell.CreateShortcut($newLink)
    $shortcut.TargetPath = Join-Path $destination 'SessionDock.exe'
    $shortcut.WorkingDirectory = $destination
    $shortcut.Description = 'SessionDock - saved PC connections'
    $shortcut.Save()

    $powershellPath = Join-Path ([Environment]::SystemDirectory) 'WindowsPowerShell\v1.0\powershell.exe'
    $registration = @{
        DisplayName = 'SessionDock Preview'
        DisplayVersion = $version
        Publisher = 'SessionDock contributors'
        InstallLocation = $destination
        UninstallString = ('"' + $powershellPath + '" -NoProfile -ExecutionPolicy Bypass -File "' + $destination + '\Uninstall-Local.ps1"')
        NoModify = 1
        NoRepair = 1
    }
    $priorRegistration = Get-ItemProperty -LiteralPath $key -ErrorAction SilentlyContinue
    $swapped = $false
    $linked = $false
    $registering = $false
    if (Get-Process -Name 'SessionDock' -ErrorAction SilentlyContinue) { throw 'Exit SessionDock before updating.' }
    # Same-volume renames leave the previous install available until registration completes.
    try {
        if ([IO.Directory]::Exists($destination)) { [IO.Directory]::Move($destination, $previous) }
        [IO.Directory]::Move($staging, $destination)
        $swapped = $true
        if ([IO.File]::Exists($shortcutPath)) { [IO.File]::Move($shortcutPath, $oldLink) }
        [IO.File]::Move($newLink, $shortcutPath)
        $linked = $true
        $registering = $true
        if (-not $priorRegistration) { New-Item -Path $key -Force | Out-Null }
        foreach ($name in $registration.Keys) {
            Set-ItemProperty -LiteralPath $key -Name $name -Value $registration[$name]
        }
    } catch {
        $failure = $_
        if ($swapped) { [IO.Directory]::Move($destination, $staging) }
        if ([IO.Directory]::Exists($previous)) { [IO.Directory]::Move($previous, $destination) }
        if ($linked) { [IO.File]::Delete($shortcutPath) }
        if ([IO.File]::Exists($oldLink)) { [IO.File]::Move($oldLink, $shortcutPath) }
        if ($registering) {
            if ($priorRegistration) {
                foreach ($name in $registration.Keys) {
                    if ($null -ne $priorRegistration.$name) { Set-ItemProperty -LiteralPath $key -Name $name -Value $priorRegistration.$name }
                    else { Remove-ItemProperty -LiteralPath $key -Name $name -ErrorAction SilentlyContinue }
                }
            } elseif (Test-Path -LiteralPath $key) { Remove-Item -LiteralPath $key }
        }
        throw "Installation did not complete. The previous state was restored. $($failure.Exception.Message)"
    }
    if ([IO.Directory]::Exists($previous)) {
        try { Remove-SessionDockFiles $previous }
        catch { Write-Warning "Review remaining files in $previous. $($_.Exception.Message)" }
    }
    if ([IO.File]::Exists($oldLink)) { Remove-Item -LiteralPath $oldLink -Force -ErrorAction Continue }
    Write-Host "SessionDock $version is installed. Open it from Start and check Settings > About. Saved PCs and credentials are retained."
} finally {
    if ([IO.Directory]::Exists($staging)) { Remove-Item -LiteralPath $staging -Recurse -Force -ErrorAction Continue }
    if ([IO.File]::Exists($newLink)) { Remove-Item -LiteralPath $newLink -Force -ErrorAction Continue }
    $setupLock.Dispose()
}
