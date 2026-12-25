#requires -Version 5.1
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') { throw 'This uninstaller requires Windows.' }
. (Join-Path $PSScriptRoot 'Install-Files.ps1')
$setupLock = Enter-SessionDockSetup
try {
    Assert-SessionDockInstall
    $retired = "$destination.removed-$([Guid]::NewGuid().ToString('N'))"
    $oldLink = "$retired.lnk"
    try {
        if ([IO.Directory]::Exists($destination)) {
            # A console started inside the installed folder otherwise holds it open.
            if (([Environment]::CurrentDirectory + '\').StartsWith(($destination + '\'), [StringComparison]::OrdinalIgnoreCase)) {
                [Environment]::CurrentDirectory = $parentDirectory
            }
            [IO.Directory]::Move($destination, $retired)
        }
        if ([IO.File]::Exists($shortcutPath)) { [IO.File]::Move($shortcutPath, $oldLink) }
        if (Test-Path -LiteralPath $key) { Remove-Item -LiteralPath $key -Recurse }
    } catch {
        if ([IO.Directory]::Exists($retired)) { [IO.Directory]::Move($retired, $destination) }
        if ([IO.File]::Exists($oldLink)) { [IO.File]::Move($oldLink, $shortcutPath) }
        throw
    }
    if ([IO.File]::Exists($oldLink)) { [IO.File]::Delete($oldLink) }
    if ([IO.Directory]::Exists($retired)) { Remove-SessionDockFiles $retired }
    Write-Host 'SessionDock was removed. Your library, backups and saved credentials were retained for reinstall.'
} finally {
    $setupLock.Dispose()
}
