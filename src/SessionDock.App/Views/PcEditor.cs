using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using SessionDock.App.ViewModels;
using SessionDock.Core;

namespace SessionDock.App.Views;

internal sealed record Choice(Guid? Id, string Label) { public override string ToString() => Label; }
internal sealed class PcEditor : Window
{
    private readonly LibraryViewModel _vm;
    private readonly ConnectionProfile _draft;
    private readonly GatewayProfile? _stagedGateway;
    private readonly TextBox _endpoint, _friendly, _width, _height;
    private readonly ComboBox _credentials, _group, _gateway, _resolution, _color, _clipboard, _sound, _routing, _certificatePolicy;
    private readonly CheckBox _bypass, _reconnect, _admin, _allMonitors, _fullscreen, _fit, _dynamic, _printers, _smartCards, _microphone;
    private readonly TextBlock _error;
    private TextBox? _invalidField;
    private readonly TabControl _tabs = new() { Margin = new Thickness(18, 0, 18, 0) };
    private readonly Panel _dimensions;
    public PcEditor(Window owner, LibraryViewModel vm, ConnectionProfile? profile, GatewayProfile? stagedGateway = null)
    {
        Owner = owner; _vm = vm; _stagedGateway = stagedGateway; _draft = profile?.DeepClone() ?? LibraryOperations.NewConnection(vm.Snapshot.Settings);
        Title = profile is null ? "Add PC" : "Configure PC";
        Width = 690; Height = 700; MinWidth = 530; MinHeight = 470;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Ui.FitToWorkArea(this);
        var root = new DockPanel();
        var header = new StackPanel { Margin = new Thickness(18, 14, 18, 0) };
        DockPanel.SetDock(header, Dock.Top);
        _endpoint = Ui.Input("PC name or IP address", profile is null ? "" : _draft.Endpoint, header);
        _endpoint.ToolTip = "Use a host name, IPv4 or [IPv6]. Add :port for a custom port.";
        AutomationProperties.SetHelpText(_endpoint, (string)_endpoint.ToolTip);
        Loaded += (_, _) => { _endpoint.Focus(); _endpoint.SelectAll(); };
        var row = new DockPanel();
        var add = Ui.Button("Add credentials…", AddCredentials);
        add.VerticalAlignment = VerticalAlignment.Bottom;
        add.Margin = new Thickness(10, 0, 0, 12);
        DockPanel.SetDock(add, Dock.Right);
        row.Children.Add(add);
        var accounts = Ui.Stack(0);
        var choices = CredentialChoices();
        _credentials = Ui.Combo("Credentials", choices, choices.FirstOrDefault(c => c.Id == _draft.CredentialId) ?? choices[0], accounts);
        row.Children.Add(accounts);
        header.Children.Add(row);
        root.Children.Add(header);

        var footer = new DockPanel { Margin = new Thickness(18, 10, 15, 10) };
        DockPanel.SetDock(footer, Dock.Bottom);
        var buttons = Ui.Footer(footer, Save, () => DialogResult = false);
        DockPanel.SetDock(buttons, Dock.Right);
        buttons.Margin = new Thickness(10, 0, 0, 0);
        buttons.VerticalAlignment = VerticalAlignment.Center;
        _error = Ui.Text(profile is null ? "Save now and connect when you’re ready." : "Changes apply the next time you connect.", 13, "MutedBrush");
        _error.VerticalAlignment = VerticalAlignment.Center;
        AutomationProperties.SetLiveSetting(_error, AutomationLiveSetting.Assertive);
        footer.Children.Add(_error);
        root.Children.Add(footer);
        root.Children.Add(_tabs);
        var general = Ui.Stack();
        _tabs.Items.Add(new TabItem { Header = "General", Content = Ui.Scroll(general) });
        var identity = Ui.Pair(general);
        _friendly = Ui.Input("Friendly name", _draft.FriendlyName, identity.Left);
        _friendly.ToolTip = "Leave blank to use the PC name.";
        var groups = vm.Snapshot.Groups.Select(g => new Choice(g.Id, g.Name)).ToList();
        _group = Ui.Combo("Group", groups, groups.FirstOrDefault(c => c.Id == _draft.GroupId) ?? groups.First(), identity.Right);
        var gateways = new List<Choice> { new(null, "No gateway") };
        gateways.AddRange(vm.Snapshot.Gateways.Select(g => new Choice(g.Id, g.Label)));
        if (stagedGateway is not null) gateways.Add(new Choice(stagedGateway.Id, stagedGateway.Label));
        _gateway = Ui.Combo("RD Gateway", gateways, gateways.FirstOrDefault(c => c.Id == _draft.GatewayId) ?? gateways.First(), general);
        _gateway.ToolTip = "Manage Remote Desktop Gateways under Settings → Gateways.";
        _bypass = Ui.Check("Try a direct connection before using the gateway", _draft.GatewayBypass, general);
        void UpdateGateway() => _bypass.Visibility = (_gateway.SelectedItem as Choice)?.Id is null ? Visibility.Collapsed : Visibility.Visible;
        _gateway.SelectionChanged += (_, _) => UpdateGateway();
        UpdateGateway();
        _reconnect = Ui.Check("Reconnect if the connection is dropped", _draft.AutoReconnect, general);
        _admin = Ui.Check("Connect to an administrative session", _draft.AdminSession, general);
        _admin.ToolTip = "Requires permission on the remote PC.";
        string[] certificateChoices = ["Strict — Require a trusted certificate", "Interactive — Show Windows warnings"];
        _certificatePolicy = Ui.Combo("Server certificate authentication", certificateChoices, certificateChoices[(int)_draft.CertificatePolicy], general);
        var warning = Ui.Text("Verify this PC with its administrator before accepting a warning.", 13, "ErrorBrush");
        general.Children.Add(warning);
        void UpdateWarning() => warning.Visibility = _certificatePolicy.SelectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
        _certificatePolicy.SelectionChanged += (_, _) => UpdateWarning();
        UpdateWarning();
        Ui.Check("Swap mouse buttons — unavailable", false, general, false);
        _routing = Ui.Options("Windows / Alt key routing", _draft.Input.KeyboardRouting, general); Ui.Note(general, "Normal Ctrl shortcuts pass to the focused remote session, including terminal Ctrl+C. Ctrl+Alt+End opens remote security options.");
        var display = Ui.Stack(); _tabs.Items.Add(new TabItem { Header = "Display", Content = Ui.Scroll(display) });
        var resolutions = new List<string> { "Default for this display", "Custom dimensions" }; resolutions.AddRange(vm.Snapshot.Resolutions.Select(r => r.Label));
        string selected = _draft.Display.AutomaticResolution ? resolutions[0] : vm.Snapshot.Resolutions.FirstOrDefault(r => r.Width == _draft.Display.Width && r.Height == _draft.Display.Height)?.Label ?? resolutions[1];
        _allMonitors = Ui.Check("Use all monitors in full screen (preview)", _draft.Display.UseAllMonitors, display);
        Ui.Note(display, "Requires two displays and host support. While enabled, Windows controls the layout and SessionDock pauses preview capture.");
        _resolution = Ui.Combo("Resolution", resolutions, selected, display);
        var size = Ui.Pair(display);
        _dimensions = (Panel)size.Left.Parent;
        _width = Ui.Input("Width (remote pixels)", _draft.Display.Width.ToString(), size.Left);
        _height = Ui.Input("Height (remote pixels)", _draft.Display.Height.ToString(), size.Right);
        _fullscreen = Ui.Check("Start session in full screen", _draft.Display.StartFullScreen, display);
        _dynamic = Ui.Check("Update remote resolution on resize", _draft.Display.DynamicResolution, display);
        _fit = Ui.Check("Fit the desktop image to the window", _draft.Display.FitToWindow, display);
        _color = Ui.Combo("Color quality (bits)", new[] { 16, 24, 32 }, _draft.Display.ColorDepth, display);
        Ui.Note(display, "Resize changes the remote desktop dimensions. Fit scales the image if the host keeps a fixed size. Remote DPI optimization is unavailable.");
        _resolution.SelectionChanged += (_, _) => UpdateDisplay();
        _allMonitors.Checked += (_, _) => UpdateDisplay();
        _allMonitors.Unchecked += (_, _) => UpdateDisplay();
        UpdateDisplay();
        var devices = Ui.Stack(); _tabs.Items.Add(new TabItem { Header = "Devices & Audio", Content = Ui.Scroll(devices) });
        _printers = Ui.Check("Printers", _draft.Redirection.Printers, devices); _smartCards = Ui.Check("Smart cards", _draft.Redirection.SmartCards, devices); _microphone = Ui.Check("Microphone", _draft.Redirection.Microphone, devices); Ui.Check("Cameras — unavailable", false, devices, false); _clipboard = Ui.Options("Clipboard", _draft.Redirection.Clipboard, devices); _sound = Ui.Options("Play sound", _draft.Redirection.Sound, devices);
        Ui.Note(devices, "The remote PC can restrict these options. Clipboard sharing works in both directions when enabled. One-way sharing is unavailable.");
        var folders = Ui.Stack(); _tabs.Items.Add(new TabItem { Header = "Folders", Content = Ui.Scroll(folders) }); Ui.Check("Redirect selected folders — unavailable", false, folders, false);
        var table = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, CanUserAddRows = false, Height = 150, IsEnabled = false, Foreground = SystemColors.ControlTextBrush }; foreach (var name in new[] { "Name", "Path", "ReadOnly" }) table.Columns.Add(new DataGridTextColumn { Header = name == "ReadOnly" ? "Read-only" : name, Binding = new System.Windows.Data.Binding(name), Width = new DataGridLength(1, DataGridLengthUnitType.Star) }); table.ItemsSource = _draft.Redirection.Folders; folders.Children.Add(table); var folderButtons = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var title in new[] { "Add", "Edit", "Remove" }) { var button = Ui.Button(title, () => { }); button.IsEnabled = false; folderButtons.Children.Add(button); } folders.Children.Add(folderButtons);
        Ui.Note(folders, "This preview cannot restrict sharing to a selected folder or enforce read-only access. Your local drives stay private.");
        Content = root;
    }
    private List<Choice> CredentialChoices() { var result = new List<Choice> { new(null, "Ask when required") }; result.AddRange(_vm.Snapshot.Credentials.Select(c => new Choice(c.Id, c.Label))); return result; }
    private void AddCredentials()
    {
        var editor = new CredentialEditor(this, _vm, null);
        if (editor.ShowDialog() != true) return;
        var next = CredentialChoices();
        _credentials.ItemsSource = next;
        _credentials.SelectedItem = next.First(c => c.Id == editor.SavedCredentialId);
    }

    private void UpdateDisplay()
    {
        bool single = _allMonitors.IsChecked != true;
        _resolution.IsEnabled = _fullscreen.IsEnabled = _dynamic.IsEnabled = _fit.IsEnabled = single;
        _dimensions.Visibility = single && _resolution.SelectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Invalid(TextBox field, string message, int? tab = null)
    {
        if (tab.HasValue) _tabs.SelectedIndex = tab.Value;
        _error.SetResourceReference(TextBlock.ForegroundProperty, "ErrorBrush");
        _error.Text = message;
        if (_invalidField != null) _invalidField.TextChanged -= ClearError;
        _invalidField = field;
        field.TextChanged += ClearError;
        UIElementAutomationPeer.FromElement(_error)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        Dispatcher.InvokeAsync(() => { field.BringIntoView(); field.Focus(); field.SelectAll(); });
    }

    private void ClearError(object sender, TextChangedEventArgs args)
    {
        if (_invalidField != null) _invalidField.TextChanged -= ClearError;
        _invalidField = null;
        _error.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        _error.Text = "Choose Save to check your changes.";
    }

    private void Save()
    {
        Ui.Safe(this, () =>
        {
            if (!EndpointParser.TryParse(_endpoint.Text, out var endpoint, out var error) || endpoint is null)
            {
                Invalid(_endpoint, error ?? "Enter a valid PC name.");
                return;
            }
            var width = _draft.Display.Width;
            var height = _draft.Display.Height;
            if (_resolution.SelectedIndex >= 2)
            {
                var preset = _vm.Snapshot.Resolutions.First(r => r.Label == (string)_resolution.SelectedItem);
                width = preset.Width;
                height = preset.Height;
            }
            else if (_dimensions.Visibility == Visibility.Visible)
            {
                if (!int.TryParse(_width.Text, out width) || width is < 200 or > 8192)
                { Invalid(_width, "Enter a width from 200 to 8192 pixels.", 1); return; }
                if (!int.TryParse(_height.Text, out height) || height is < 200 or > 8192)
                { Invalid(_height, "Enter a height from 200 to 8192 pixels.", 1); return; }
            }
            _draft.CertificatePolicy = (RdpCertificatePolicy)_certificatePolicy.SelectedIndex;
            _draft.Host = endpoint.Host; _draft.Port = endpoint.Port; _draft.FriendlyName = _friendly.Text.Trim(); _draft.CredentialId = (_credentials.SelectedItem as Choice)?.Id; _draft.GroupId = ((Choice)_group.SelectedItem).Id ?? Group.DefaultId; _draft.GatewayId = (_gateway.SelectedItem as Choice)?.Id;
            _draft.GatewayBypass = _draft.GatewayId.HasValue && _bypass.IsChecked == true; _draft.AutoReconnect = _reconnect.IsChecked == true; _draft.AdminSession = _admin.IsChecked == true; _draft.SwapMouseButtons = false; _draft.Input.KeyboardRouting = (KeyboardRouting)_routing.SelectedValue;
            _draft.Display.AutomaticResolution = _resolution.SelectedIndex == 0; _draft.Display.Width = width; _draft.Display.Height = height; _draft.Display.UseAllMonitors = _allMonitors.IsChecked == true; _draft.Display.StartFullScreen = _fullscreen.IsChecked == true; _draft.Display.FitToWindow = _fit.IsChecked == true; _draft.Display.DynamicResolution = _dynamic.IsChecked == true; _draft.Display.ColorDepth = (int)_color.SelectedItem; _draft.Display.HighDpi = false;
            _draft.Redirection.Printers = _printers.IsChecked == true; _draft.Redirection.SmartCards = _smartCards.IsChecked == true; _draft.Redirection.Microphone = _microphone.IsChecked == true; _draft.Redirection.Clipboard = (ClipboardMode)_clipboard.SelectedValue; _draft.Redirection.Sound = (SoundMode)_sound.SelectedValue; _draft.Redirection.Cameras = false; _draft.Redirection.RedirectFolders = false;
            var errors = ProfileValidator.Validate(_draft); if (errors.Count > 0) { Invalid(_friendly, errors[0], 0); return; }
            // Clear the old image before a reused PC ID can point to another desktop.
            var previous = _vm.Snapshot.Connections.FirstOrDefault(pc => pc.Id == _draft.Id);
            if (previous is not null && !SessionRecovery.SameDestination(previous, _draft)) _vm.ClearPcPreview(_draft.Id);
            if (_stagedGateway is not null && _draft.GatewayId == _stagedGateway.Id)
                _vm.Store.SaveConnectionWithGateway(_draft, _stagedGateway);
            else _vm.Store.SaveConnection(_draft);
            _vm.Reload();
            DialogResult = true;
        });
    }
}
