using System.ComponentModel;
using System.Security.Cryptography;
using System.Windows.Threading;
using SessionDock.Infrastructure;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Forms.Integration;
using System.Windows.Input;
using SessionDock.App.ViewModels;
using SessionDock.Core;
using SessionDock.Rdp.Windows;

namespace SessionDock.App.Views;

internal sealed class SessionWindow : Window
{
    private readonly LibraryViewModel _vm;
    private readonly ConnectionProfile _profile;
    private readonly WindowsFormsHost _host = new();
    private readonly TextBlock _status = Ui.Text("Disconnected. Preparing the installed RDP control.", 13);
    private readonly Button _retry, _different, _disconnect, _fullscreen;
    private readonly GatewayProfile? _gateway;
    private readonly TextBlock _heading = Ui.Text("Preparing connection", 24);
    private readonly TextBlock _message = Ui.Text("", 15);
    private readonly ScrollViewer _recovery;
    private readonly WrapPanel _toolbar;
    private bool _starting, _closed, _temporaryCredentials, _destinationChanged;
    private SessionState _state = SessionState.Disconnected;
    private RdpSessionControl? _control;
    private bool _fullScreen, _closeWithoutPrompt, _fullScreenTransition;
    private WindowState _savedWindowState;
    private Rect _savedBounds;
    private readonly DispatcherTimer _previewTimer = new() { Interval = TimeSpan.FromSeconds(5) };
    private SavedPreview? _lastPreview;
    private WindowPreviewCapture? _windowCapture;
    private bool _captureBusy;
    private int _captureGeneration;
    private string _previewStatus = "Previews are off.";
    private string _lastStatusMessage = "";
    private string _controlVersion = "Not started";
    private bool _previewWarningShown;
    public SessionWindow(LibraryViewModel vm, ConnectionProfile profile, bool promptForPcCredentials = false)
    {
        _vm = vm;
        _profile = profile.DeepClone();
        if (vm.Snapshot.Gateways.FirstOrDefault(g => g.Id == profile.GatewayId) is { } gateway) _gateway = gateway with { };
        Title = $"{profile.DisplayName} — SessionDock";
        Width = 1100; Height = 750; MinWidth = 600; MinHeight = 380;
        Ui.FitToWorkArea(this);

        var root = new DockPanel();
        _toolbar = new WrapPanel { Margin = new Thickness(5) };
        DockPanel.SetDock(_toolbar, Dock.Top);
        _disconnect = Ui.Button("Disconnect", DisconnectWithPreview);
        _fullscreen = Ui.Button("Full screen", () => RequestFullScreen(!_fullScreen));
        _toolbar.Children.Add(_disconnect);
        _toolbar.Children.Add(_fullscreen);
        _toolbar.Children.Add(Ui.Button("Remote security keys…", () => MessageBox.Show(this, "Focus the remote desktop and press Ctrl+Alt+End to open its Windows security screen.", "Remote security keys")));
        _toolbar.Children.Add(Ui.Button("Connection details", Details));
        root.Children.Add(_toolbar);
        _status.Margin = new Thickness(12, 4, 12, 8);
        DockPanel.SetDock(_status, Dock.Bottom);
        AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
        root.Children.Add(_status);

        var panel = Ui.Stack(24);
        panel.MaxWidth = 550;
        panel.VerticalAlignment = VerticalAlignment.Center;
        panel.Children.Add(Ui.Text(profile.Endpoint, 14, "AccentBrush"));
        panel.Children.Add(_heading);
        panel.Children.Add(_message);
        var actions = new WrapPanel { Margin = new Thickness(-3, 12, 0, 8) };
        _retry = Ui.Button("Retry", () => StartConnection(false));
        _retry.SetResourceReference(BackgroundProperty, "AccentSurfaceBrush");
        _different = Ui.Button("Use different credentials", UseDifferentCredentials);
        actions.Children.Add(_retry);
        actions.Children.Add(_different);
        actions.Children.Add(Ui.Button("Connection details", Details));
        panel.Children.Add(actions);
        Ui.Note(panel, profile.CredentialId.HasValue
            ? "Retry uses the saved PC account. Different credentials apply only to this connection."
            : "Enter your account for this connection only. Your saved PC stays unchanged.");
        if (_gateway is not null) Ui.Note(panel, "Your RD Gateway keeps its own sign-in settings.");
        _recovery = Ui.Scroll(panel);
        _recovery.VerticalContentAlignment = VerticalAlignment.Center;
        var body = new Grid();
        body.Children.Add(_host);
        body.Children.Add(_recovery);
        root.Children.Add(body);
        Content = root;
        ShowRemote(false);

        _previewTimer.Tick += async (_, _) => await CapturePreviewAsync();
        _vm.Changed += OnLibraryChanged;
        _vm.PreviewInvalidated += OnPreviewInvalidated;
        ContentRendered += OnFirstRender;
        void OnFirstRender(object? sender, EventArgs args)
        {
            ContentRendered -= OnFirstRender;
            StartConnection(promptForPcCredentials);
        }
        Closing += OnClosing;
        Closed += (_, _) =>
        {
            _closed = true;
            _vm.Changed -= OnLibraryChanged;
            _vm.PreviewInvalidated -= OnPreviewInvalidated;
            StopPreviewCapture();
            ForgetPreview();
            try { ReleaseControl(); }
            catch (Exception) { /* The parent can release ActiveX first during shutdown. */ }
            try { _host.Dispose(); }
            catch (Exception) { /* Complete window shutdown if the native host is already gone. */ }
        };
        _host.SizeChanged += (_, _) => ResizeRemote();
        DpiChanged += (_, _) => ResizeRemote();
        PreviewKeyDown += (_, e) =>
        {
            if (_control is null) return;
            if (e.Key == Key.Home && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Alt)) { _disconnect.Focus(); e.Handled = true; }
            else if (e.Key == Key.F11 && Keyboard.Modifiers == ModifierKeys.Control) { RequestFullScreen(!_fullScreen); e.Handled = true; }
        };
    }

    private void ShowRemote(bool visible)
    {
        _host.Visibility = _toolbar.Visibility = _status.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        _recovery.Visibility = visible ? Visibility.Collapsed : Visibility.Visible;
    }

    private void ReleaseControl()
    {
        var control = _control;
        _control = null;
        if (control is null) return;
        control.StateChanged -= OnStateChanged;
        try { _host.Child = null; }
        finally { control.Dispose(); }
    }

    public void UseDifferentCredentials()
    {
        if (_different.IsEnabled) StartConnection(true);
    }

    private void StartConnection(bool promptForPcCredentials)
    {
        if (_starting || _closed || _control is not null) return;
        _starting = true;
        try
        {
            if (!CheckDestination()) return;
            using var credentials = promptForPcCredentials
                ? ResolveCredentials(null, "Use different credentials")
                : ResolveCredentials(_profile.CredentialId, "Destination PC credentials");
            if (credentials is null)
            {
                ShowRecovery(SessionState.Disconnected, "Connection cancelled", "No sign-in was attempted.");
                return;
            }
            if (!CheckDestination()) return;
            using var gatewayCredentials = _gateway is null ? null : ResolveCredentials(_gateway.CredentialId, "RD Gateway credentials");
            if (_gateway is not null && gatewayCredentials is null)
            {
                ShowRecovery(SessionState.Disconnected, "Connection cancelled", "Gateway sign-in was cancelled. No connection was started.");
                return;
            }
            if (!CheckDestination()) return;
            // A saved account without a password also prompts, and the user can change the username.
            _temporaryCredentials = promptForPcCredentials || _profile.CredentialId is { } accountId &&
                !_vm.Snapshot.Credentials.Any(account => account.Id == accountId &&
                    account.Username == credentials.Username && account.Domain == credentials.Domain);
            ShowRemote(true);
            _host.UpdateLayout();
            var control = _control = new RdpSessionControl();
            ((ISupportInitialize)control).BeginInit();
            _host.Child = control;
            ((ISupportInitialize)control).EndInit();
            _controlVersion = control.ControlVersion;
            control.StateChanged += OnStateChanged;
            control.FullScreenRequested += (_, _) => { if (_control == control) RequestFullScreen(true); };
            control.LeaveFullScreenRequested += (_, _) => { if (_control == control) RequestFullScreen(false); };
            control.MinimizeRequested += (_, _) => { if (_control == control) WindowState = WindowState.Minimized; };
            control.FocusReleased += (_, _) => { if (_control == control) _disconnect.Focus(); };
            control.AuthenticationDialogParentWindow = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            control.Connect(_profile, credentials, _gateway, gatewayCredentials);
        }
        catch (Exception ex)
        {
            var message = ex switch
            {
                Win32Exception or System.IO.InvalidDataException when _control is null => "Windows could not load the saved account. Check Credential Manager or use different credentials for this PC.",
                NotSupportedException => ex.Message,
                _ => $"Windows could not start Remote Desktop (0x{ex.HResult:X8}). Check the PC settings and try again."
            };
            ShowRecovery(SessionState.Failed, "Couldn’t start the connection", message, code: ex.HResult);
        }
        finally { _starting = false; }
    }

    private bool CheckDestination()
    {
        if (_closed) return false;
        if (!_destinationChanged && SessionRecovery.MatchesDestination(_profile, _gateway, _vm.Snapshot)) return true;
        ShowRecovery(SessionState.Failed, "Saved PC changed", "Close this window and open the PC from the library to use its current settings.", false);
        return false;
    }

    private void ShowRecovery(SessionState state, string title, string message, bool canRetry = true, int? code = null)
    {
        if (_closed) return;
        StopPreviewCapture();
        SavePreview();
        SetFullScreen(false);
        try { ReleaseControl(); }
        catch (Exception)
        {
            canRetry = false;
            message += " Windows could not release the previous session. Close this window before trying again.";
        }
        _heading.Text = title;
        _message.Text = message;
        _lastStatusMessage = message + (code is { } value ? $" (code {value})" : "");
        _retry.IsEnabled = _different.IsEnabled = canRetry;
        _state = state;
        ShowRemote(false);
        _vm.SetSessionState(_profile.Id, state, message, code);
        AutomationProperties.SetHelpText(_retry, $"{title}. {message}");
        if (IsActive && canRetry) _retry.Focus();
    }

    private SessionCredentials? ResolveCredentials(Guid? id, string title)
    {
        var metadata = _vm.Snapshot.Credentials.FirstOrDefault(c => c.Id == id);
        if (metadata is not null)
        {
            using var secret = _vm.Vault.Read(metadata.Id);
            if (secret is not null) return new SessionCredentials(metadata.Username, secret, metadata.Domain);
        }
        var prompt = new CredentialPrompt(this, title, metadata); return prompt.ShowDialog() == true ? prompt.Credentials : null;
    }
    private void OnStateChanged(object? sender, RdpStateChangedEventArgs e)
    {
        if (_closed || sender != _control) return;
        if (e.State is SessionState.Disconnected or SessionState.Failed)
        {
            // Retire the ActiveX instance after the native callback returns, before offering another attempt.
            var heading = e.State == SessionState.Failed ? "Connection ended" :
                _state == SessionState.Disconnecting ? "Disconnected" : "Session ended";
            Dispatcher.BeginInvoke(() =>
            {
                if (sender == _control) ShowRecovery(e.State, heading, e.Message, code: e.Code);
            });
            return;
        }
        _state = e.State;
        _lastStatusMessage = e.Message + (e.Code is { } value ? $" (code {value})" : "");
        _status.ToolTip = e.Message;
        if (e.State == SessionState.Connected) StartPreviewCapture();
        else StopPreviewCapture();
        _status.Text = e.State == SessionState.Connected && e.Message == "Signed in. Requested features may be restricted by remote host policy."
            ? "Connected · Host policies may limit features."
            : _lastStatusMessage;
        _vm.SetSessionState(_profile.Id, e.State, e.Message, e.Code);
        _disconnect.IsEnabled = e.State != SessionState.Disconnecting;
        _disconnect.Content = e.State switch
        {
            SessionState.Reconnecting => "Cancel reconnect",
            SessionState.Connecting or SessionState.Authenticating => "Cancel connection",
            _ => "Disconnect"
        };
        AutomationProperties.SetName(_disconnect, (string)_disconnect.Content);
        _fullscreen.IsEnabled = e.State == SessionState.Connected && _control?.CanFullScreen == true;
        _fullscreen.ToolTip = _fullscreen.IsEnabled ? "Ctrl+Alt+Break toggles full screen" : "Full screen is unavailable for this connection.";
        if (e.State == SessionState.Connected) { _control?.Focus(); ResizeRemote(); }
    }
    private void OnPreviewInvalidated(Guid pcId)
    {
        if (_profile.Id != pcId || _destinationChanged) return;
        _destinationChanged = true;
        StopPreviewCapture();
        ForgetPreview();
        _previewStatus = "Preview capture stopped because the saved PC or account changed.";
    }
    private void OnLibraryChanged(object? sender, EventArgs e)
    {
        if (!SessionRecovery.MatchesDestination(_profile, _gateway, _vm.Snapshot)) OnPreviewInvalidated(_profile.Id);
        if (_destinationChanged) return;
        if (!_vm.Snapshot.Settings.ScreenshotThumbnails) { StopPreviewCapture(); ForgetPreview(); _previewStatus = "Previews are off."; }
        else if (_control?.State == SessionState.Connected) StartPreviewCapture();
    }
    private bool CaptureEnabled => !_destinationChanged && _vm.Snapshot.Settings.ScreenshotThumbnails && !_profile.Display.UseAllMonitors && !_temporaryCredentials;
    private void StartPreviewCapture()
    {
        if (!CaptureEnabled)
        {
            _previewStatus = _destinationChanged ? "Preview capture stopped because the saved PC or account changed."
                : !_vm.Snapshot.Settings.ScreenshotThumbnails ? "Previews are off."
                : _temporaryCredentials ? "Previews are skipped when using different credentials."
                : "Previews are unavailable for sessions using all monitors.";
            return;
        }
        if (_windowCapture is null)
        {
            try
            {
                _windowCapture = new WindowPreviewCapture(new System.Windows.Interop.WindowInteropHelper(this).Handle);
                _previewStatus = "Windows window capture started; waiting for a usable remote image.";
            }
            catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or NotSupportedException or ArgumentException or InvalidOperationException)
            { _previewStatus = $"Windows window capture unavailable (0x{ex.HResult:X8}); trying native rendering."; }
        }
        _previewTimer.Start();
    }
    private void StopPreviewCapture()
    {
        _previewTimer.Stop(); _captureGeneration++;
        var capture = _windowCapture; _windowCapture = null;
        try { capture?.Dispose(); }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or ObjectDisposedException)
        { _previewStatus = "Window capture stopped; native cleanup was unavailable."; }
    }
    private async System.Threading.Tasks.Task CapturePreviewAsync()
    {
        if (_captureBusy || !CaptureEnabled || _control?.State != SessionState.Connected || WindowState == WindowState.Minimized) return;
        _captureBusy = true;
        int generation = _captureGeneration;
        byte[]? png = null;
        try
        {
            if (_windowCapture is not null) png = await _windowCapture.TryCaptureAsync(_control);
            if (generation != _captureGeneration || !_vm.Snapshot.Settings.ScreenshotThumbnails || _control.IsDisposed || _control.State != SessionState.Connected)
            { if (png is not null) CryptographicOperations.ZeroMemory(png); return; }
            png ??= RdpPreviewCapture.TryCapture(_control);
            if (generation != _captureGeneration || !_vm.Snapshot.Settings.ScreenshotThumbnails || _control.State != SessionState.Connected)
            { if (png is not null) CryptographicOperations.ZeroMemory(png); return; }
            if (png is null) { _previewStatus = "No usable remote image received yet. Keep the session visible for a few seconds; the previous preview is retained."; return; }
            ForgetPreview(); _lastPreview = new(DateTimeOffset.UtcNow, png);
            _previewStatus = "Preview captured at " + _lastPreview.CapturedAt.ToLocalTime().ToString("T") + "; saved when this session ends.";
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException or ArgumentException or NotSupportedException or System.IO.IOException)
        { if (generation == _captureGeneration) _previewStatus = $"Preview capture unavailable (0x{ex.HResult:X8}). The connection is unaffected."; }
        finally { _captureBusy = false; }
    }
    private void ForgetPreview()
    {
        if (_lastPreview is not null) CryptographicOperations.ZeroMemory(_lastPreview.Png);
        _lastPreview = null;
    }
    private void SavePreview()
    {
        if (_lastPreview is null) return;
        try
        {
            if (CaptureEnabled && SessionRecovery.MatchesDestination(_profile, _gateway, _vm.Snapshot))
            { _vm.Previews.Save(_profile.Id, _lastPreview); _previewStatus = "Last-session preview saved."; _vm.PreviewChanged(); }
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or Win32Exception or ArgumentException)
        {
            if (!_previewWarningShown) { _vm.Notifications.Insert(0, "A last-session preview could not be saved. The connection was not affected."); _previewWarningShown = true; }
        }
        finally { ForgetPreview(); }
    }
    private void DisconnectWithPreview()
    {
        // A synchronous final native redraw may work; otherwise retain the last compositor sample.
        if (_lastPreview is null && CaptureEnabled && _control?.State == SessionState.Connected && WindowState != WindowState.Minimized)
        {
            var png = RdpPreviewCapture.TryCapture(_control);
            if (png is not null) { ForgetPreview(); _lastPreview = new(DateTimeOffset.UtcNow, png); }
        }
        StopPreviewCapture();
        SavePreview();
        if (_control is not { } active || _state == SessionState.Disconnecting) return;
        var prior = _state;
        active.Disconnect();
        // A cancelled handshake may never produce OnDisconnected. Disposing the host ends that attempt.
        if (prior is SessionState.Connecting or SessionState.Authenticating or SessionState.Reconnecting)
            ShowRecovery(SessionState.Disconnected, "Connection cancelled", "Automatic retries have stopped. No sign-out was requested.");
    }
    private void ResizeRemote()
    {
        if (_control is null || _profile.Display.UseAllMonitors || !_profile.Display.DynamicResolution) return;
        var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(_host);
        _control.ResizeRemote((int)Math.Clamp(_host.ActualWidth * dpi.DpiScaleX, 200, 8192), (int)Math.Clamp(_host.ActualHeight * dpi.DpiScaleY, 200, 8192));
    }
    private void RequestFullScreen(bool full)
    {
        if (_fullScreenTransition || _fullScreen == full) return;
        _fullScreenTransition = true;
        try { if (_control?.SetFullScreen(full) == true) SetFullScreen(full); }
        finally { _fullScreenTransition = false; }
    }
    private void SetFullScreen(bool full)
    {
        if (_fullScreen == full) return;
        _fullScreen = full;
        _fullscreen.Content = full ? "Exit full screen" : "Full screen";
        AutomationProperties.SetName(_fullscreen, (string)_fullscreen.Content);
        if (_profile.Display.UseAllMonitors) return;
        if (full)
        {
            _savedWindowState = WindowState; _savedBounds = new Rect(Left, Top, Width, Height); WindowState = WindowState.Normal; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; WindowState = WindowState.Maximized;
        }
        else
        {
            WindowState = WindowState.Normal; WindowStyle = WindowStyle.SingleBorderWindow; ResizeMode = ResizeMode.CanResize; Left = _savedBounds.Left; Top = _savedBounds.Top; Width = _savedBounds.Width; Height = _savedBounds.Height; WindowState = _savedWindowState;
        }
    }
    private void Details()
    {
        var limitations = _control?.Limitations ?? [];
        MessageBox.Show(this, $"Endpoint: {_profile.Endpoint}\nServer certificate authentication: {_profile.CertificatePolicy}\nControl version: {_controlVersion}\nState: {_state}\nLast status: {_lastStatusMessage}\nPreview capture: {_previewStatus}\n\nConnected is shown only after the native control reports completed logon. Device redirection depends on remote policy.\n\n" + string.Join("\n\n", limitations), "Connection details");
    }
    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (!_closeWithoutPrompt && _control?.State is SessionState.Connected or SessionState.Connecting or SessionState.Authenticating or SessionState.Reconnecting)
        {
            if (!Ui.Confirm(this, "Disconnect and close this session? The remote user stays signed in.")) { e.Cancel = true; return; }
        }
        try { DisconnectWithPreview(); } catch { /* Disposing the control below releases local resources even after COM failure. */ }
    }
    public void CloseWithoutPrompt() { _closeWithoutPrompt = true; Close(); }
}
