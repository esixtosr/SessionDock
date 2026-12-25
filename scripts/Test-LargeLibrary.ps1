#requires -Version 5.1
using namespace System.Windows.Automation

[CmdletBinding()]
param([string]$Executable = '', [string]$Configuration = 'Release')
$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') { throw 'Windows with an interactive desktop is required.' }
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
$root = Split-Path $PSScriptRoot -Parent
if (-not $Executable) { $Executable = Join-Path $root 'artifacts\SessionDock-win-x64\SessionDock.exe' }
$project = Join-Path $root 'tests\SessionDock.WindowsTests\SessionDock.WindowsTests.csproj'
$outputDirectory = Join-Path $root 'artifacts\verification'
$testData = Join-Path ([IO.Path]::GetTempPath()) ('SessionDock-UiTest-' + [Guid]::NewGuid().ToString('N'))
$app = $null
$created = $false
$report = [ordered]@{
    schemaVersion = 1
    utc = [DateTime]::UtcNow.ToString('O')
    os = [Environment]::OSVersion.Version.ToString()
    syntheticProfiles = 1000
    networkAccess = $false
    realLogin = 'Not tested'
    status = 'Failed'
    timingNote = 'Single run including UI Automation and polling delays. No performance threshold.'
    tests = @()
}

function Wait-LibraryWindow {
    $deadline = [DateTime]::UtcNow.AddSeconds(45)
    do {
        $app.Refresh()
        if ($app.HasExited) { throw 'SessionDock closed before displaying the test library.' }
        if ($app.MainWindowHandle -ne [IntPtr]::Zero -and $app.MainWindowTitle -eq 'SessionDock') {
            $window = [AutomationElement]::FromHandle($app.MainWindowHandle)
            if ($window.Current.ProcessId -eq $app.Id) { return $window }
        }
        Start-Sleep -Milliseconds 100
    } while ([DateTime]::UtcNow -lt $deadline)
    throw 'Timed out waiting for the isolated library window.'
}

function Wait-Control([string]$Name, [ControlType]$Type) {
    $condition = [AndCondition]::new(
        [PropertyCondition]::new([AutomationElement]::NameProperty, $Name),
        [PropertyCondition]::new([AutomationElement]::ControlTypeProperty, $Type))
    $deadline = [DateTime]::UtcNow.AddSeconds(25)
    do {
        $control = $main.FindFirst([TreeScope]::Descendants, $condition)
        if ($control -and $control.Current.IsEnabled -and -not $control.Current.IsOffscreen) { return $control }
        Start-Sleep -Milliseconds 100
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "Timed out waiting for '$Name'."
}

function Switch-View([string]$ExpectedAction) {
    $button = Wait-Control 'Grid / List' ([ControlType]::Button)
    $button.GetCurrentPattern([InvokePattern]::Pattern).Invoke()
    # Invoke is asynchronous. Wait on the toolbar before searching a potentially stale grid or list.
    $deadline = [DateTime]::UtcNow.AddSeconds(25)
    while ($button.Current.HelpText -ne $ExpectedAction) {
        if ([DateTime]::UtcNow -ge $deadline) { throw "The view button never changed to '$ExpectedAction'." }
        Start-Sleep -Milliseconds 100
    }
}

function Wait-Grid([string]$Count, [string]$FirstPc) {
    # Read the existing footer before looking for a card. Never enumerate every card.
    $deadline = [DateTime]::UtcNow.AddSeconds(25)
    while ($footer.Current.Name -ne ($Count + $suffix)) {
        if ([DateTime]::UtcNow -ge $deadline) { throw "The library did not report $Count and zero sessions." }
        Start-Sleep -Milliseconds 100
    }
    [void](Wait-Control 'Connection actions' ([ControlType]::Button))
    [void](Wait-Control $FirstPc ([ControlType]::Text))
}

function Record-Pass([string]$Name) {
    $report.tests += [ordered]@{ name = $Name; result = 'Passed'; elapsedMs = $timer.ElapsedMilliseconds }
    Write-Host "PASS $Name ($($timer.ElapsedMilliseconds) ms)"
    $timer.Restart()
}

try {
    if (-not (Test-Path -LiteralPath $Executable -PathType Leaf)) { throw 'Publish the Windows application first.' }
    $dll = Join-Path (Split-Path $Executable -Parent) 'SessionDock.dll'
    $version = ([Diagnostics.FileVersionInfo]::GetVersionInfo($dll).ProductVersion -split '\+')[0]
    $report.version = $version
    $divider = '   ' + [char]0x00B7 + '   '
    $suffix = $divider + "SessionDock $version" + $divider + '0 session windows'
    [void](New-Item -ItemType Directory -Path $testData)
    $created = $true
    $timer = [Diagnostics.Stopwatch]::StartNew()
    & dotnet run --project $project -c $Configuration --no-build --no-restore -- --seed-library $testData
    if ($LASTEXITCODE -ne 0) { throw 'Could not seed the synthetic library. Build the Windows tests first.' }
    Record-Pass 'Seed and read back 1,000 fictional PCs without credentials or gateways'

    $app = Start-Process -FilePath $Executable -ArgumentList @('--ui-test-data', ('"' + $testData + '"')) -PassThru
    # Retain the process handle so Windows PowerShell can read the exit code even after a fast shutdown.
    [void]$app.Handle
    $main = Wait-LibraryWindow
    $footer = Wait-Control ('1000 PCs' + $suffix) ([ControlType]::Text)
    Wait-Grid '1000 PCs' 'Lab PC 0001'
    Record-Pass 'Open the published app in grid view with 1,000 PCs'

    Switch-View 'Switch to grid view'
    $table = Wait-Control 'Saved PCs' ([ControlType]::DataGrid)
    $report.listRows = $table.GetCurrentPattern([GridPattern]::Pattern).Current.RowCount
    if ($report.listRows -ne 1000) { throw "Expected 1,000 list rows, found $($report.listRows)." }
    Record-Pass 'Switch to list view and count 1,000 rows'

    Switch-View 'Switch to list view'
    Wait-Grid '1000 PCs' 'Lab PC 0001'
    Record-Pass 'Return to the full grid'

    $search = Wait-Control 'Search connections' ([ControlType]::Edit)
    $search.GetCurrentPattern([ValuePattern]::Pattern).SetValue('lab-1000.invalid')
    Wait-Grid '1 PC' 'Lab PC 1000'
    Record-Pass 'Find the last PC by host and display one result'

    $clear = Wait-Control 'Clear search' ([ControlType]::Button)
    $clear.GetCurrentPattern([InvokePattern]::Pattern).Invoke()
    Wait-Grid '1000 PCs' 'Lab PC 0001'
    Record-Pass 'Clear search and restore 1,000 PCs'

    $main.GetCurrentPattern([WindowPattern]::Pattern).Close()
    if (-not $app.WaitForExit(15000) -or $app.ExitCode -ne 0) { throw 'SessionDock did not exit cleanly.' }
    Record-Pass 'Exit normally'
    $report.status = 'Passed'
}
catch {
    $report.failure = $_.Exception.Message
    throw
}
finally {
    try {
        if ($app -and -not $app.HasExited) { $app.Kill(); [void]$app.WaitForExit(5000) }
        if ($created) {
            if ([IO.File]::GetAttributes($testData) -band [IO.FileAttributes]::ReparsePoint) { throw 'Unexpected test directory link.' }
            foreach ($file in 'library.db', 'library.db-wal', 'library.db-shm', 'library.db-journal') {
                [IO.File]::Delete((Join-Path $testData $file))
            }
            [IO.Directory]::Delete($testData)
        }
    } catch {
        $report.status = 'Failed'
        $report.cleanupFailure = $_.Exception.Message
        throw
    } finally {
        [void][IO.Directory]::CreateDirectory($outputDirectory)
        $report | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $outputDirectory 'large-library.json') -Encoding UTF8
    }
}
