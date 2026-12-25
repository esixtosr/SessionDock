# Shared by setup and removal. Never enumerate or modify the user's library.
function Enter-SessionDockSetup {
    if (Get-Process -Name 'SessionDock' -ErrorAction SilentlyContinue) {
        throw 'Exit SessionDock, including the tray icon and session windows, then try again.'
    }
    [void][IO.Directory]::CreateDirectory($parentDirectory)
    Assert-OrdinaryFolder $parentDirectory
    try {
        return [IO.FileStream]::new("$destination.setup.lock", [IO.FileMode]::CreateNew,
            [IO.FileAccess]::ReadWrite, [IO.FileShare]::None, 1, [IO.FileOptions]::DeleteOnClose)
    } catch { throw 'Setup cannot start. Close any other SessionDock installer and check your access to the Programs folder.' }
}

function Assert-OrdinaryFolder([string]$Directory) {
    if (([IO.File]::GetAttributes($Directory) -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
        throw "Setup cannot use a linked folder. Check $Directory"
    }
}

function Assert-SessionDockInstall {
    $registration = Get-ItemProperty -LiteralPath $key -ErrorAction SilentlyContinue
    if ($registration -and $registration.InstallLocation -ne $destination) {
        throw 'The existing SessionDock registration points to a different location. Check Installed Apps first.'
    }
    if (Test-Path -LiteralPath $destination) {
        Assert-OrdinaryFolder $destination
        # A missing executable is a reason to repair. Require independent product markers.
        $hasApp = [IO.File]::Exists("$destination\SessionDock.exe") -or [IO.File]::Exists("$destination\SessionDock.dll")
        $hasSetup = [IO.File]::Exists("$destination\Uninstall-Local.ps1") -or [IO.File]::Exists("$destination\FILES.sha256")
        if (-not $registration -or -not $hasApp -or -not $hasSetup) {
            throw "Setup will not replace an unrecognized folder. Check $destination"
        }
    }
    if ((Test-Path -LiteralPath $shortcutPath) -and -not $registration) {
        throw 'A Start menu shortcut named SessionDock already exists. Rename it before installing.'
    }
}

function Read-SessionDockFiles([string]$Directory) {
    $files = @{}
    foreach ($line in [IO.File]::ReadAllLines("$Directory\FILES.sha256")) {
        if (-not ($line -cmatch '^([0-9a-f]{64})  ([A-Za-z0-9_][A-Za-z0-9_.-]*(?:/[A-Za-z0-9_][A-Za-z0-9_.-]*)*)$')) {
            throw 'Invalid file list. Extract a fresh copy of the Windows ZIP.'
        }
        $digest = $Matches[1]
        $name = $Matches[2].Replace('/', '\')
        if ($name -eq 'FILES.sha256' -or $files.ContainsKey($name) -or $name -match '\.(\\|$)' -or
            $name -match '(^|\\)(CON|NUL|AUX|PRN|COM[0-9]|LPT[0-9])([.\\]|$)') {
            throw "Invalid or duplicate file in the Windows download. Check $name"
        }
        $files[$name] = $digest
    }
    foreach ($name in @('SessionDock.exe', 'SessionDock.dll', 'SessionDock.runtimeconfig.json', 'SessionDock.deps.json',
            'Install-Files.ps1', 'Install-Local.ps1', 'Uninstall-Local.ps1', 'coreclr.dll', 'PresentationFramework.dll')) {
        if (-not $files.ContainsKey($name)) { throw "The Windows download is incomplete. Missing $name" }
    }
    return $files
}

function Remove-SessionDockFiles([string]$Directory) {
    # Older installers had no file list. Keep the previous folder intact in that case.
    $manifest = Join-Path $Directory 'FILES.sha256'
    if ([IO.File]::Exists($manifest)) {
        try { $files = Read-SessionDockFiles $Directory }
        catch {
            Write-Warning "The previous file list is unreadable. Its files were kept in $Directory for review."
            return
        }
        $folders = [Collections.Generic.HashSet[string]]::new()
        foreach ($name in $files.Keys) {
            $file = Join-Path $Directory $name
            if (-not [IO.File]::Exists($file)) { continue }
            $folder = [IO.Path]::GetDirectoryName($file)
            while ($folder -ne $Directory) {
                Assert-OrdinaryFolder $folder
                [void]$folders.Add($folder)
                $folder = [IO.Path]::GetDirectoryName($folder)
            }
            if ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -eq $files[$name]) {
                [IO.File]::Delete($file)
            }
        }
        foreach ($folder in ($folders | Sort-Object -Descending)) {
            if (-not [IO.Directory]::GetFileSystemEntries($folder).Length) { [IO.Directory]::Delete($folder) }
        }
        [IO.File]::Delete($manifest)
        if (-not [IO.Directory]::GetFileSystemEntries($Directory).Length) { [IO.Directory]::Delete($Directory); return }
    }
    Write-Warning "Files outside this installer's control were kept in $Directory. Review this folder before removing it."
}

$parentDirectory = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Programs'
$destination = Join-Path $parentDirectory 'SessionDock'
$key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\SessionDock'
$shortcutPath = Join-Path ([Environment]::GetFolderPath('Programs')) 'SessionDock.lnk'
