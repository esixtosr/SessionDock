#requires -Version 5.1
[CmdletBinding()]
param([string]$Executable = '', [switch]$CaptureScreenshots)
$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') { throw 'Windows with an interactive desktop is required.' }
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
$root = Split-Path $PSScriptRoot -Parent
if (-not $Executable) { $Executable = Join-Path $root 'artifacts\SessionDock-win-x64\SessionDock.exe' }
if (-not (Test-Path $Executable)) { throw 'Build the application first or provide -Executable with the full path to SessionDock.exe.' }
$testData = Join-Path ([IO.Path]::GetTempPath()) ('SessionDock-UiTest-' + [Guid]::NewGuid().ToString('N'))
$script:process = $null
$script:testingSignIn = $false
$report = [ordered]@{ schemaVersion=1; utc=[DateTime]::UtcNow.ToString('O'); os=[Environment]::OSVersion.Version.ToString(); tests=@(); realLogin='Not tested'; networkAccess=$false; screenshotsRequested=[bool]$CaptureScreenshots; screenshots=@(); screenshotWarnings=@() }
function Find-Element([System.Windows.Automation.AutomationElement]$Parent, [string]$Name, [System.Windows.Automation.ControlType]$Type) {
    $conditions = [System.Windows.Automation.AndCondition]::new(
        [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty, $Name),
        [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ControlTypeProperty, $Type))
    $Parent.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $conditions)
}
function Wait-Window([string]$Title) {
    $deadline = [DateTime]::UtcNow.AddSeconds(15)
    do {
        $condition = [System.Windows.Automation.AndCondition]::new([System.Windows.Automation.Condition[]]@(
            [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ProcessIdProperty, [int]$script:process.Id),
            [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty, $Title),
            [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Window)))
        # WPF owned modal windows can be below their owner in the UIA tree.
        # Keep exact process, title, and window-type checks while finding them.
        $window = [System.Windows.Automation.AutomationElement]::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
        if ($window) { return $window }
        Start-Sleep -Milliseconds 150
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "Timed out waiting for '$Title'."
}
function Wait-Element($Parent, [string]$Name, [System.Windows.Automation.ControlType]$Type) {
    $deadline = [DateTime]::UtcNow.AddSeconds(6)
    do {
        $element = Find-Element $Parent $Name $Type
        if ($element -and $element.Current.IsEnabled -and -not $element.Current.IsOffscreen) { return $element }
        Start-Sleep -Milliseconds 100
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "Timed out waiting for '$Name' to be visible and enabled."
}
function Invoke-ConnectionMenuItem([string]$Name) {
    # WPF popups can be siblings of the main window in the automation tree.
    $condition = [System.Windows.Automation.AndCondition]::new([System.Windows.Automation.Condition[]]@(
        [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ProcessIdProperty, [int]$script:process.Id),
        [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty, $Name),
        [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::MenuItem)))
    $deadline = [DateTime]::UtcNow.AddSeconds(6)
    do {
        $action = [System.Windows.Automation.AutomationElement]::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
        if ($action) {
            $action.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
            return
        }
        Start-Sleep -Milliseconds 100
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "Missing connection action '$Name'."
}
function Invoke-Button($Window,[string]$Name) {
    $button = Find-Element $Window $Name ([System.Windows.Automation.ControlType]::Button)
    if (-not $button) { throw "Button '$Name' was not found." }
    $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}
function Set-Field($Window,[string]$Name,[string]$Value) {
    $field = Find-Element $Window $Name ([System.Windows.Automation.ControlType]::Edit)
    if (-not $field) { throw "Field '$Name' was not found." }
    $field.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($Value)
}
function Select-ComboItem($Window, [string]$Label, [string]$Choice) {
    $combo = Find-Element $Window $Label ([System.Windows.Automation.ControlType]::ComboBox)
    if (-not $combo) { throw "Missing dropdown '$Label'." }
    $combo.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    $deadline = [DateTime]::UtcNow.AddSeconds(5)
    do {
        $item = Find-Element $combo $Choice ([System.Windows.Automation.ControlType]::ListItem)
        if ($item) { break }; Start-Sleep -Milliseconds 100
    } while ([DateTime]::UtcNow -lt $deadline)
    if (-not $item) { throw "Missing choice '$Choice' in '$Label'." }
    $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    $combo.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Collapse()
    $selected = $combo.GetCurrentPattern([System.Windows.Automation.SelectionPattern]::Pattern).Current.GetSelection()
    if ($selected.Count -ne 1 -or $selected[0].Current.Name -ne $Choice) { throw "Dropdown '$Label' did not select '$Choice'." }
}
function Select-SettingsPage($Window, [string]$Name) {
    $item = Find-Element $Window $Name ([System.Windows.Automation.ControlType]::ListItem)
    if (-not $item) { throw "Missing settings category '$Name'." }
    $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    $deadline = [DateTime]::UtcNow.AddSeconds(5)
    do {
        if (Find-Element $Window $Name ([System.Windows.Automation.ControlType]::Text)) { return }
        Start-Sleep -Milliseconds 100
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "Settings category '$Name' did not finish loading."
}
function Save-AppScreenshot([System.Windows.Automation.AutomationElement]$Window, [string]$Name) {
    if (-not $CaptureScreenshots -or $script:testingSignIn) { return }
    $bitmap = $null
    $graphics = $null
    $previousDpi = [IntPtr]::Zero
    try {
        if ($Name -notin @('library', 'settings', 'about', 'editor', 'light', 'list', 'general', 'failure')) { throw 'Only known isolated-test windows may be captured.' }
        if ($Window.Current.Name -notin @('SessionDock', 'SessionDock Settings', 'Add PC')) { throw 'Screenshot skipped outside library, editor and settings.' }
        if ($Window.Current.ProcessId -ne $script:process.Id) { throw 'The capture window does not belong to the isolated test application.' }
        Add-Type -AssemblyName System.Drawing
        if (-not ('SessionDock.UiSmokeCapture' -as [type])) {
            Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
namespace SessionDock {
    public static class UiSmokeCapture {
        [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hwnd, uint command);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);
        [DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int value, int size);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out Rect value, int size);
        public static Rect FrameBounds(IntPtr hwnd) {
            Rect rect;
            if (DwmGetWindowAttribute(hwnd, 9, out rect, Marshal.SizeOf(typeof(Rect))) != 0)
                throw new InvalidOperationException("Visible window bounds are unavailable.");
            return rect;
        }
        [DllImport("dwmapi.dll")] public static extern int DwmFlush();
        // GW_HWNDPREV walks windows above the target in stacking order. Refuse
        // overlapping visible windows, and bound traversal if the desktop changes.
        public static bool IsUnobscured(IntPtr target, int left, int top, int right, int bottom) {
            int count = 0;
            var seen = new System.Collections.Generic.HashSet<IntPtr>();
            for (IntPtr hwnd = GetWindow(target, 3); hwnd != IntPtr.Zero; hwnd = GetWindow(hwnd, 3)) {
                if (++count > 512 || !seen.Add(hwnd)) return false;
                if (!IsWindowVisible(hwnd) || IsIconic(hwnd)) continue;
                int cloaked;
                if (DwmGetWindowAttribute(hwnd, 14, out cloaked, 4) == 0 && cloaked != 0) continue;
                Rect other;
                if (GetWindowRect(hwnd, out other) && other.Right > left && other.Left < right && other.Bottom > top && other.Top < bottom) return false;
            }
            return true;
        }
    }
}
'@
        }
        $handle = [IntPtr]$Window.Current.NativeWindowHandle
        if ($handle -eq [IntPtr]::Zero) { throw 'The app window has no native handle.' }
        $pattern = $Window.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern)
        $pattern.SetWindowVisualState([System.Windows.Automation.WindowVisualState]::Normal)
        [void][SessionDock.UiSmokeCapture]::SetForegroundWindow($handle)
        $deadline = [DateTime]::UtcNow.AddSeconds(2)
        while ([SessionDock.UiSmokeCapture]::GetForegroundWindow() -ne $handle -and [DateTime]::UtcNow -lt $deadline) {
            Start-Sleep -Milliseconds 100
        }
        if ([SessionDock.UiSmokeCapture]::GetForegroundWindow() -ne $handle -or -not [SessionDock.UiSmokeCapture]::IsWindowVisible($handle) -or [SessionDock.UiSmokeCapture]::IsIconic($handle)) {
            throw 'The app window could not be made visible and foreground; no image was captured.'
        }
        # DWM extended frame bounds omit the invisible resize margins around WPF windows.
        $previousDpi = [SessionDock.UiSmokeCapture]::SetThreadDpiAwarenessContext([IntPtr](-4))
        if ($previousDpi -eq [IntPtr]::Zero) { throw 'Physical-pixel capture context is unavailable.' }
        Start-Sleep -Milliseconds 150
        [void][SessionDock.UiSmokeCapture]::DwmFlush()
        $bounds = [SessionDock.UiSmokeCapture]::FrameBounds($handle)
        if ($bounds.Left -ge $bounds.Right -or $bounds.Top -ge $bounds.Bottom) {
            throw 'The app window has no valid visible bounds.'
        }
        $virtualLeft = [SessionDock.UiSmokeCapture]::GetSystemMetrics(76)
        $virtualTop = [SessionDock.UiSmokeCapture]::GetSystemMetrics(77)
        $virtualRight = $virtualLeft + [SessionDock.UiSmokeCapture]::GetSystemMetrics(78)
        $virtualBottom = $virtualTop + [SessionDock.UiSmokeCapture]::GetSystemMetrics(79)
        $left = [Math]::Max($bounds.Left, $virtualLeft)
        $top = [Math]::Max($bounds.Top, $virtualTop)
        $right = [Math]::Min($bounds.Right, $virtualRight)
        $bottom = [Math]::Min($bounds.Bottom, $virtualBottom)
        $width = $right - $left
        $height = $bottom - $top
        if ($width -le 0 -or $height -le 0 -or ([long]$width * $height) -gt 33554432) { throw 'The clipped window bounds are empty or too large.' }
        if (-not [SessionDock.UiSmokeCapture]::IsUnobscured($handle, $left, $top, $right, $bottom)) { throw 'Another window overlaps the app; no image was captured.' }
        $bitmap = [System.Drawing.Bitmap]::new($width, $height, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
        $graphics.CopyFromScreen($left, $top, 0, 0, [System.Drawing.Size]::new($width, $height), [System.Drawing.CopyPixelOperation]::SourceCopy)
        $after = [SessionDock.UiSmokeCapture]::FrameBounds($handle)
        if ([SessionDock.UiSmokeCapture]::GetForegroundWindow() -ne $handle -or -not $bounds.Equals($after) -or -not [SessionDock.UiSmokeCapture]::IsUnobscured($handle, $left, $top, $right, $bottom)) {
            throw 'The window moved, lost focus, or became obscured during capture; the image was discarded.'
        }
        $screenshotDirectory = Join-Path $root 'artifacts\verification\screenshots'
        New-Item -Path $screenshotDirectory -ItemType Directory -Force | Out-Null
        $imagePath = Join-Path $screenshotDirectory ($Name + '.png')
        $bitmap.Save($imagePath, [System.Drawing.Imaging.ImageFormat]::Png)
        $report.screenshots += @{ name=$Name; result='Captured'; file=('screenshots/' + $Name + '.png'); width=$width; height=$height; syntheticData=$true }
        Write-Host "Captured synthetic app window: $imagePath"
    } catch {
        $warning = "Optional $Name screenshot skipped: $($_.Exception.Message)"
        $report.screenshotWarnings += $warning
        Write-Host $warning
    } finally {
        try { if ($null -ne $graphics) { $graphics.Dispose() } } catch { }
        try { if ($null -ne $bitmap) { $bitmap.Dispose() } } catch { }
        try { if ($previousDpi -ne [IntPtr]::Zero) { [void][SessionDock.UiSmokeCapture]::SetThreadDpiAwarenessContext($previousDpi) } } catch { }
    }
}
function Save-UiFailureDiagnostics {
    try {
        if ($null -eq $script:process -or $script:testingSignIn) { return }
        $condition = [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ProcessIdProperty, [int]$script:process.Id)
        $elements = [System.Windows.Automation.AutomationElement]::RootElement.FindAll([System.Windows.Automation.TreeScope]::Descendants, $condition)
        $items = @()
        $windows = @()
        $count = [Math]::Min($elements.Count, 300)
        for ($i = 0; $i -lt $count; $i++) {
            try {
                $element = $elements.Item($i)
                $current = $element.Current
                $items += [ordered]@{
                    name = $current.Name
                    controlType = $current.ControlType.ProgrammaticName
                    nativeHandle = $current.NativeWindowHandle
                    enabled = $current.IsEnabled
                    offscreen = $current.IsOffscreen
                    bounds = $current.BoundingRectangle.ToString()
                }
                if ($current.ControlType -eq [System.Windows.Automation.ControlType]::Window) { $windows += $element }
            } catch { }
        }
        $diagnosticDirectory = Join-Path $root 'artifacts\verification'
        New-Item -Path $diagnosticDirectory -ItemType Directory -Force | Out-Null
        [ordered]@{ processId=$script:process.Id; totalElements=$elements.Count; truncated=($elements.Count -gt $count); elements=$items } |
            ConvertTo-Json -Depth 6 | Set-Content (Join-Path $diagnosticDirectory 'ui-failure-tree.json') -Encoding UTF8
        $report.diagnostics = 'ui-failure-tree.json (isolated test-process names/types only; no control values)'
        Write-Host "Process-owned UI diagnostics saved: $diagnosticDirectory\ui-failure-tree.json"
        if ($CaptureScreenshots -and $windows.Count -gt 0) {
            # A modal is usually the final descendant window. The screenshot
            # helper verifies process ownership, foreground state, and occlusion.
            Save-AppScreenshot $windows[-1] 'failure'
        }
    } catch {
        $report.diagnosticWarning = 'Could not collect process-owned UI diagnostics: ' + $_.Exception.Message
        Write-Host $report.diagnosticWarning
    }
}
function Start-TestApp {
    $script:process = Start-Process -FilePath $Executable -ArgumentList @('--ui-test-data', ('"' + $testData + '"')) -PassThru
    Wait-Window 'SessionDock'
}
function Stop-TestApp($Window) {
    Invoke-Button $Window 'Exit SessionDock'
    if (-not $script:process.WaitForExit(10000)) { throw 'Application did not exit after Exit SessionDock.' }
}
try {
    $main = Start-TestApp
    Invoke-Button $main 'Add PC'
    $editor = Wait-Window 'Add PC'
    Set-Field $editor 'PC name or IP address' 'office.invalid:99999'
    Invoke-Button $editor 'Save'
    [void](Wait-Element $editor 'Port must be a number from 1 to 65535.' ([System.Windows.Automation.ControlType]::Text))
    $report.tests += @{name='Invalid port keeps the draft open and shows an inline correction';result='Passed'}
    Set-Field $editor 'PC name or IP address' 'office.invalid'
    Set-Field $editor 'Friendly name' 'Office PC'
    Save-AppScreenshot $editor 'editor'
    Select-ComboItem $editor 'Server certificate authentication' ('Interactive ' + [char]0x2014 + ' Show Windows warnings')
    $report.tests += @{name='Styled certificate dropdown preserves policy selection';result='Passed'}
    Invoke-Button $editor 'Cancel'
    $main = Wait-Window 'SessionDock'
    if (-not (Find-Element $main 'Add your first PC' ([System.Windows.Automation.ControlType]::Text))) { throw 'Cancel did not preserve the empty library.' }
    $report.tests += @{name='Cancel discards PC draft';result='Passed'}
    Invoke-Button $main 'Add PC'
    $editor = Wait-Window 'Add PC'
    Set-Field $editor 'PC name or IP address' 'offline-test.invalid:3390'
    Set-Field $editor 'Friendly name' 'Office PC'
    Invoke-Button $editor 'Save'
    $main = Wait-Window 'SessionDock'
    $deadline = [DateTime]::UtcNow.AddSeconds(5)
    do {
        $cardName = Find-Element $main 'Office PC' ([System.Windows.Automation.ControlType]::Text)
        if ($cardName) { break }; Start-Sleep -Milliseconds 100
    } while ([DateTime]::UtcNow -lt $deadline)
    if (-not $cardName) { throw 'Saved PC did not appear.' }
    $report.tests += @{name='Save PC without connecting';result='Passed'}
    Stop-TestApp $main
    $main = Start-TestApp
    $textType = [System.Windows.Automation.ControlType]::Text
    $buttonType = [System.Windows.Automation.ControlType]::Button
    [void](Wait-Element $main 'Office PC' $textType)
    $report.tests += @{name='Profile persists after restart';result='Passed'}
    Save-AppScreenshot $main 'library'
    Set-Field $main 'Search connections' 'absent-example'
    [void](Wait-Element $main 'No matching PCs' $textType)
    if (Find-Element $main 'Office PC' $textType) { throw 'The search left a non-matching PC visible.' }
    Invoke-Button $main 'Clear search'
    [void](Wait-Element $main 'Office PC' $textType)
    $report.tests += @{name='Search filters the library and Clear search restores the PC';result='Passed'}
    Invoke-Button $main 'Grid / List'
    $grid = Wait-Element $main 'Saved PCs' ([System.Windows.Automation.ControlType]::DataGrid)
    if ($grid.GetCurrentPattern([System.Windows.Automation.GridPattern]::Pattern).Current.RowCount -ne 1) { throw 'List view lost the saved PC.' }
    Save-AppScreenshot $main 'list'
    Invoke-Button $main 'Grid / List'
    [void](Wait-Element $main 'Connection actions' $buttonType)
    $report.tests += @{name='Grid and list show the same saved PC';result='Passed'}

    # This profile always prompts. Never enter credentials or approve a connection.
    $script:testingSignIn = $true
    Invoke-Button $main 'Connection actions'
    Invoke-ConnectionMenuItem 'Connect'
    $sessionTitle = 'Office PC ' + [char]0x2014 + ' SessionDock'
    $promptTitles = @('Destination PC credentials', 'Use different credentials', 'Destination PC credentials')
    for ($attempt = 0; $attempt -lt $promptTitles.Count; $attempt++) {
        $promptTitle = $promptTitles[$attempt]
        $prompt = Wait-Window $promptTitle
        [void](Wait-Element $prompt 'Cancel' $buttonType)
        Invoke-Button $prompt 'Cancel'
        $session = Wait-Window $sessionTitle
        [void](Wait-Element $session 'Connection cancelled' $textType)
        [void](Wait-Element $session 'Retry' $buttonType)
        if ($attempt -eq 0) { Invoke-Button $session 'Use different credentials' }
        if ($attempt -eq 1) { Invoke-Button $session 'Retry' }
    }
    $session.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close()
    $script:testingSignIn = $false
    $report.tests += @{name='Cancel sign-in, request different credentials and retry the original prompt without connecting';result='Passed'}
    Invoke-Button $main 'Settings'
    $settings = Wait-Window 'SessionDock Settings'
    $general = Find-Element $settings 'General' ([System.Windows.Automation.ControlType]::ListItem)
    if ($general) { $general.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select() }
    Save-AppScreenshot $settings 'general'
    foreach ($category in @('General','Personalization','Full Screen Mode','Notifications','Keyboard','Resolutions','Credentials','Gateways','Groups','About')) {
        Select-SettingsPage $settings $category
    }
    $expectedVersion = ([Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path (Split-Path $Executable -Parent) 'SessionDock.dll')).ProductVersion -split '\+')[0]
    $aboutVersion = Find-Element $settings ("SessionDock " + $expectedVersion) ([System.Windows.Automation.ControlType]::Text)
    if (-not $aboutVersion) { throw 'About does not show the running app version.' }
    $report.tests += @{name='About shows the actual app version';result='Passed'}
    Save-AppScreenshot $settings 'about'
    $script:testingSignIn = $true
    Select-SettingsPage $settings 'Credentials'
    $addItem = 'Add' + [char]0x2026
    Invoke-Button $settings $addItem
    $account = Wait-Window 'Add credentials'
    [void](Wait-Element $account 'Cancel' $buttonType)
    Invoke-Button $account 'Cancel'
    $settings = Wait-Window 'SessionDock Settings'
    [void](Wait-Element $settings 'Nothing saved yet. Choose Add to get started.' $textType)
    $script:testingSignIn = $false
    Select-SettingsPage $settings 'Gateways'
    Invoke-Button $settings $addItem
    $gateway = Wait-Window 'Add RD Gateway'
    Set-Field $gateway 'Friendly name' 'Test gateway'
    Set-Field $gateway 'RD Gateway server (DNS name or address)' 'gateway.invalid'
    Invoke-Button $gateway 'Save'
    $settings = Wait-Window 'SessionDock Settings'
    [void](Wait-Element $settings 'RD Gateways' ([System.Windows.Automation.ControlType]::List))
    $report.tests += @{name='Cancel an empty credential editor and save a separate offline gateway';result='Passed'}
    Select-SettingsPage $settings 'Groups'
    $groups = Wait-Element $settings 'PC groups' ([System.Windows.Automation.ControlType]::List)
    $fallback = $groups.FindFirst([System.Windows.Automation.TreeScope]::Children,
        [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::ListItem))
    if (-not $fallback) { throw 'Missing fallback group.' }
    $fallback.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    foreach ($name in @('Move up','Move down','Remove')) {
        $button = Find-Element $settings $name $buttonType
        if (-not $button -or $button.Current.IsEnabled) { throw "Saved Devices must disable $name." }
    }
    $report.tests += @{name='Saved Devices cannot be moved or removed';result='Passed'}
    Select-SettingsPage $settings 'Keyboard'
    Select-ComboItem $settings 'Windows and Alt shortcuts for new PCs' 'On this PC'
    if ($env:RUNNER_ENVIRONMENT -eq 'github-hosted') {
        # Reserve and release on one thread, without sending any actual keys to Windows.
        if (-not ('SessionDock.HotkeyTest' -as [type])) {
            Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
namespace SessionDock {
    public static class HotkeyTest {
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool UnregisterHotKey(IntPtr window, int id);
        public static bool Available() {
            if (!RegisterHotKey(IntPtr.Zero, 0x5210, 0x4003, 'D')) {
                if (Marshal.GetLastWin32Error() == 1409) return false;
                throw new InvalidOperationException("Shortcut test could not query Windows.");
            }
            if (!UnregisterHotKey(IntPtr.Zero, 0x5210)) throw new InvalidOperationException("Shortcut cleanup failed.");
            return true;
        }
    }
}
'@
        }
        if (-not [SessionDock.HotkeyTest]::Available()) { throw 'Shortcut test requires a clean desktop.' }
        Select-ComboItem $settings 'Quick Launcher shortcut' 'Ctrl+Alt+D'
        if ([SessionDock.HotkeyTest]::Available()) { throw 'The active shortcut was not registered.' }
        Select-ComboItem $settings 'Quick Launcher shortcut' 'None'
        if (-not [SessionDock.HotkeyTest]::Available()) { throw 'Windows did not release the shortcut.' }
        $report.tests += @{name='Shortcut registration prevents a second registration and None releases it';result='Passed'}
    }
    Select-SettingsPage $settings 'Personalization'
    Select-ComboItem $settings 'Appearance' 'Light'
    Save-AppScreenshot $settings 'light'
    Select-ComboItem $settings 'Appearance' 'Dark'
    $report.tests += @{name='Styled appearance dropdown switches light and dark';result='Passed'}
    $previewToggle = Find-Element $settings 'Save last-session previews' ([System.Windows.Automation.ControlType]::CheckBox)
    if (-not $previewToggle) { throw 'Preview opt-in setting is missing.' }
    $toggle = $previewToggle.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
    if ($toggle.Current.ToggleState -ne [System.Windows.Automation.ToggleState]::Off) { throw 'Preview capture must default to off.' }
    $toggle.Toggle()
    Invoke-Button $settings 'Done'
    $report.tests += @{name='Ten settings categories accessible';result='Passed'}
    Stop-TestApp (Wait-Window 'SessionDock')
    $main = Start-TestApp
    $duplicate = Start-Process -FilePath $Executable -ArgumentList @('--ui-test-data', ('"' + $testData + '"')) -PassThru
    if (-not $duplicate.WaitForExit(10000)) {
        if (-not $duplicate.HasExited) { $duplicate.Kill() }
        throw 'A second launch opened another process for the same library.'
    }
    if ($duplicate.ExitCode -ne 0 -or $script:process.HasExited) { throw 'The second launch did not leave the original app running.' }
    $report.tests += @{name='Second launch exits and keeps the running library usable';result='Passed'}
    Invoke-Button $main 'Settings'
    $settings = Wait-Window 'SessionDock Settings'
    Select-SettingsPage $settings 'Gateways'
    $gateways = Wait-Element $settings 'RD Gateways' ([System.Windows.Automation.ControlType]::List)
    $savedGateway = $gateways.FindFirst([System.Windows.Automation.TreeScope]::Children,
        [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::ListItem))
    if (-not $savedGateway) { throw 'Gateway did not survive restart.' }
    $savedGateway.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    Invoke-Button $settings ('Edit' + [char]0x2026)
    $gateway = Wait-Window 'Edit RD Gateway'
    $hostField = Wait-Element $gateway 'RD Gateway server (DNS name or address)' ([System.Windows.Automation.ControlType]::Edit)
    if ($hostField.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value -ne 'gateway.invalid') { throw 'Wrong gateway after restart.' }
    Invoke-Button $gateway 'Cancel'
    $settings = Wait-Window 'SessionDock Settings'
    $report.tests += @{name='Saved gateway address survives restart and can be reviewed without connecting';result='Passed'}
    Select-SettingsPage $settings 'Keyboard'
    $routing = Find-Element $settings 'Windows and Alt shortcuts for new PCs' ([System.Windows.Automation.ControlType]::ComboBox)
    $saved = $routing.GetCurrentPattern([System.Windows.Automation.SelectionPattern]::Pattern).Current.GetSelection()
    if ($saved.Count -ne 1 -or $saved[0].Current.Name -ne 'On this PC') { throw 'Shortcut routing default did not survive restart.' }
    $report.tests += @{name='Keyboard routing default survives restart';result='Passed'}
    Select-SettingsPage $settings 'Personalization'
    $previewToggle = Find-Element $settings 'Save last-session previews' ([System.Windows.Automation.ControlType]::CheckBox)
    if ($previewToggle.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Current.ToggleState -ne [System.Windows.Automation.ToggleState]::On) { throw 'Preview opt-in did not survive restart.' }
    Invoke-Button $settings 'Clear previews'
    $notice = Wait-Window 'Previews cleared'
    Invoke-Button $notice 'OK'
    $settings = Wait-Window 'SessionDock Settings'
    $previewToggle = Find-Element $settings 'Save last-session previews' ([System.Windows.Automation.ControlType]::CheckBox)
    if ($previewToggle.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Current.ToggleState -ne [System.Windows.Automation.ToggleState]::Off) { throw 'Clear previews did not disable capture.' }
    Save-AppScreenshot $settings 'settings'
    Invoke-Button $settings 'Done'
    $report.tests += @{name='Preview defaults off, opt-in persists, clear disables capture';result='Passed'}
    Stop-TestApp (Wait-Window 'SessionDock')
    $report.status='Passed'
    'UI smoke checks passed. No remote connection was attempted. DPI, Narrator, remote keys and installation still require manual tests.'
} catch {
    $originalFailure = $_
    $report.status='Failed'; $report.failure=$_.Exception.Message
    Save-UiFailureDiagnostics
    throw $originalFailure
} finally {
    # Only the process started for this isolated test is terminated on a failed check.
    if ($script:process -and -not $script:process.HasExited) { Stop-Process -Id $script:process.Id }
    $out = Join-Path $root 'artifacts\verification'; New-Item $out -ItemType Directory -Force | Out-Null
    $report | ConvertTo-Json -Depth 6 | Set-Content (Join-Path $out 'ui-smoke.json') -Encoding UTF8
    Write-Host "Test metadata retained at $testData; report at $out\ui-smoke.json."
}
