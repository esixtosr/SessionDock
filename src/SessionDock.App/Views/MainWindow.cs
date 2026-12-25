using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Security.Cryptography;
using Microsoft.Win32;
using SessionDock.App.ViewModels;
using SessionDock.Core;
using Forms = System.Windows.Forms;

namespace SessionDock.App.Views;

public sealed class MainWindow : Window
{
    private readonly LibraryViewModel _vm;
    private readonly Dictionary<Guid, SessionWindow> _sessions = [];
    private readonly ContentControl _content = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
    private readonly TextBox _search = new() { Margin = new Thickness(0), ToolTip = "Search by PC, host, group or credential label (Ctrl+F)" };
    private readonly Dictionary<Guid, Border> _cards = [];
    private readonly List<(Guid Id, Border Frame)> _pendingPreviews = [];
    private readonly Button _direction;
    private readonly Button _viewMode;
    private readonly Button _notifications;
    private readonly WrapPanel _toolbar = new() { Margin = new Thickness(0, 0, 0, 12) };
    private readonly Grid _searchContainer = new() { Margin = new Thickness(3, 0, 3, 12) };
    private readonly Grid _layout = new();
    private readonly ColumnDefinition _sidebarColumn = new() { Width = new GridLength(240) };
    private readonly TextBlock _heading = Ui.Text("Devices", 26);
    private readonly TextBlock _count = Ui.Text("", 12, "MutedBrush");
    private string _section = "Devices";
    private Guid? _selected;
    private System.Drawing.Icon? _trayIcon;
    private Forms.NotifyIcon? _tray;
    private bool _exiting;
    private readonly Dictionary<string, Button> _navigation = [];
    public MainWindow(LibraryViewModel vm)
    {
        _vm = vm; Title = "SessionDock"; Width = 1200; Height = 780; MinWidth = 760; MinHeight = 520; Ui.FitToWorkArea(this);
        // Keep the initial library entirely within the available desktop, including the taskbar inset.
        Left = SystemParameters.WorkArea.Left + (SystemParameters.WorkArea.Width - Width) / 2;
        Top = SystemParameters.WorkArea.Top + (SystemParameters.WorkArea.Height - Height) / 2;
        _layout.ColumnDefinitions.Add(_sidebarColumn); _layout.ColumnDefinitions.Add(new ColumnDefinition());
        var sidebar = new DockPanel { Background = Ui.Brush("PanelBrush"), Margin = new Thickness(0, 0, 12, 0) };
        sidebar.SetResourceReference(BackgroundProperty, "PanelBrush");
        var bottom = Ui.Stack(); bottom.Children.Add(Ui.Button("Settings", OpenSettings)); bottom.Children.Add(Ui.Button("Exit SessionDock", ExitApp)); DockPanel.SetDock(bottom, Dock.Bottom); sidebar.Children.Add(bottom);
        var nav = Ui.Stack(20);
        var brand = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 10) };
        var brandLabel = new System.Windows.Shapes.Path { Data = Geometry.Parse("M 0 14 L 14 0 L 28 14 L 14 28 Z M 8 14 L 14 8 L 20 14 L 14 20 Z"), Width = 24, Height = 24, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        brandLabel.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "AccentBrush");
        var emblem = new Border { Width = 38, Height = 38, CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 10, 0), Child = brandLabel };
        emblem.SetResourceReference(Border.BorderBrushProperty, "AccentBrush"); brand.Children.Add(emblem);
        var wordmark = Ui.Text("SessionDock", 22); wordmark.FontWeight = FontWeights.SemiBold; wordmark.VerticalAlignment = VerticalAlignment.Center; brand.Children.Add(wordmark); nav.Children.Add(brand);
        var caption = Ui.Text("REMOTE DESKTOP", 10, "MutedBrush"); caption.FontFamily = new FontFamily("Consolas"); caption.Margin = new Thickness(0, 0, 0, 24); nav.Children.Add(caption);
        foreach (var section in new[] { "Favorites", "Devices", "Apps" })
        {
            var button = Ui.Button(section, () => Navigate(section));
            button.HorizontalContentAlignment = HorizontalAlignment.Left; button.Padding = new Thickness(16, 12, 16, 12); button.Margin = new Thickness(0, 3, 0, 3);
            _navigation[section] = button; nav.Children.Add(button);
        }
        sidebar.Children.Add(Ui.Scroll(nav)); _layout.Children.Add(sidebar);
        var main = new DockPanel { Margin = new Thickness(8, 18, 18, 12) }; Grid.SetColumn(main, 1); _layout.Children.Add(main);
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 12) }; DockPanel.SetDock(header, Dock.Top);
        _heading.VerticalAlignment = VerticalAlignment.Center; _heading.Margin = new Thickness(12, 0, 0, 0);
        void SetSidebar(bool visible)
        {
            _sidebarColumn.Width = new GridLength(visible ? 240 : 0);
            sidebar.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        }
        SetSidebar(Width >= 900);
        var collapse = Ui.Button("☰", () => SetSidebar(sidebar.Visibility != Visibility.Visible));
        collapse.ToolTip = "Show or hide sidebar"; AutomationProperties.SetName(collapse, "Show or hide sidebar"); DockPanel.SetDock(collapse, Dock.Left); header.Children.Add(collapse); header.Children.Add(_heading); main.Children.Add(header);
        var toolbar = _toolbar; DockPanel.SetDock(toolbar, Dock.Top);
        var add = Ui.Button("＋ Add", () => { }); var addMenu = new ContextMenu(); addMenu.Items.Add(Item("Add PC", () => Edit(null))); addMenu.Items.Add(Item("Add Group", AddGroup)); addMenu.Items.Add(Item("Import RDP file…", ImportRdp)); add.ContextMenu = addMenu; add.Click += (_, _) => { addMenu.PlacementTarget = add; addMenu.IsOpen = true; }; add.SetResourceReference(Button.ForegroundProperty, "AccentBrush"); add.SetResourceReference(Button.BorderBrushProperty, "AccentBrush"); toolbar.Children.Add(add);
        _notifications = Ui.Button("Notifications", ShowNotifications);
        toolbar.Children.Add(_notifications);
        _viewMode = Ui.Button("Grid / List", () => { _vm.Snapshot.Settings.View = _vm.Snapshot.Settings.View == LibraryView.Grid ? LibraryView.List : LibraryView.Grid; _vm.SaveSettings(); });
        toolbar.Children.Add(_viewMode);
        var sort = new ComboBox { ItemsSource = new[] { "Name", "Last connected", "Date added" }, SelectedIndex = (int)vm.Snapshot.Settings.Sort, Width = 150, Margin = new Thickness(4), ToolTip = "Sort connections" };
        AutomationProperties.SetName(sort, "Sort connections");
        sort.SelectionChanged += (_, _) =>
        {
            if (sort.SelectedIndex >= 0 && sort.SelectedIndex != (int)_vm.Snapshot.Settings.Sort)
                Ui.Safe(this, () => { _vm.Snapshot.Settings.Sort = (LibrarySort)sort.SelectedIndex; _vm.SaveSettings(); });
        };
        toolbar.Children.Add(sort);
        _direction = Ui.Button("↑", () => { _vm.Snapshot.Settings.SortDescending = !_vm.Snapshot.Settings.SortDescending; _vm.SaveSettings(); });
        toolbar.Children.Add(_direction);
        var view = Ui.Button("View options", () => { });
        view.Click += (_, _) =>
        {
            var menu = new ContextMenu { PlacementTarget = view };
            var settings = _vm.Snapshot.Settings;
            var groups = Item("Group cards", () => Ui.Safe(this, () => { settings.GroupConnections = !settings.GroupConnections; _vm.SaveSettings(); }));
            groups.IsChecked = settings.GroupConnections;
            menu.Items.Add(groups);
            menu.Items.Add(new Separator());
            foreach (var size in Enum.GetValues<CardSize>())
            {
                var choice = Item($"{size} cards", () => Ui.Safe(this, () => { settings.CardSize = size; _vm.SaveSettings(); }));
                choice.IsChecked = settings.CardSize == size;
                menu.Items.Add(choice);
            }
            menu.IsOpen = true;
        };
        toolbar.Children.Add(view);
        main.Children.Add(toolbar);
        AutomationProperties.SetName(_search, "Search connections");
        AutomationProperties.SetAcceleratorKey(_search, "Ctrl+F");
        AutomationProperties.SetAcceleratorKey(add, "Ctrl+N");
        var searchContainer = _searchContainer; searchContainer.Children.Add(_search); DockPanel.SetDock(searchContainer, Dock.Top);
        _search.Padding = new Thickness(12, 8, 42, 8);
        var watermark = new TextBlock { Text = "Search PCs…   Ctrl+F", Margin = new Thickness(15, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
        watermark.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        searchContainer.Children.Add(watermark);
        var clear = Ui.Button("×", ClearSearch);
        clear.HorizontalAlignment = HorizontalAlignment.Right; clear.Padding = new Thickness(7, 0, 7, 0);
        clear.MinHeight = 26; clear.Margin = new Thickness(4); clear.Visibility = Visibility.Collapsed;
        clear.ToolTip = "Clear search (Esc)"; AutomationProperties.SetName(clear, "Clear search");
        searchContainer.Children.Add(clear);
        _search.TextChanged += (_, _) =>
        {
            watermark.Visibility = _search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            clear.Visibility = _search.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            _vm.Query = _search.Text;
            Refresh(resetScroll: true);
        };
        main.Children.Add(searchContainer);
        PreviewKeyDown += (_, e) =>
        {
            if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.N) Edit(null);
            else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F)
            {
                if (_section == "Apps") Navigate("Devices");
                _search.Focus(); _search.SelectAll();
            }
            else if (_search.IsKeyboardFocused && Keyboard.Modifiers == ModifierKeys.None && e.Key == Key.Escape) ClearSearch();
            else if (_search.IsKeyboardFocused && Keyboard.Modifiers == ModifierKeys.None && e.Key is Key.Enter or Key.Down) FocusResult();
            else return;
            e.Handled = true;
        };
        _vm.Changed += (_, _) => sort.SelectedIndex = (int)_vm.Snapshot.Settings.Sort;
        DockPanel.SetDock(_count, Dock.Bottom); main.Children.Add(_count); main.Children.Add(_content); Content = _layout;
        _vm.Changed += (_, _) => { Refresh(); ConfigureTray(); }; Closing += OnClosing; Loaded += (_, _) => { Refresh(); ConfigureTray(); };
    }
    private static MenuItem Item(string title, Action action) { var item = new MenuItem { Header = title }; item.Click += (_, _) => action(); return item; }
    private void Navigate(string section)
    {
        _section = section;
        _vm.FavoritesOnly = section == "Favorites";
        _toolbar.Visibility = _searchContainer.Visibility = section == "Apps" ? Visibility.Collapsed : Visibility.Visible;
        Refresh(resetScroll: true);
    }
    private void ClearSearch() { _search.Clear(); _search.Focus(); }
    private void FocusResult(Guid? preferred = null)
    {
        if (_content.Content is DataGrid grid && grid.Items.Count > 0)
        {
            if (preferred is null || grid.SelectedIndex < 0) grid.SelectedIndex = 0;
            grid.CurrentCell = new DataGridCellInfo(grid.SelectedItem, grid.Columns[0]);
            grid.ScrollIntoView(grid.SelectedItem); grid.Focus();
        }
        else if (preferred is { } id && _cards.TryGetValue(id, out var card) && card.IsVisible) card.Focus();
        else _cards.Values.FirstOrDefault(c => c.IsVisible)?.Focus();
    }
    private void Refresh(bool resetScroll = false)
    {
        var priorOffset = !resetScroll && _content.Content is ScrollViewer oldScroll ? oldScroll.VerticalOffset : 0;
        var restoreFocus = _content.IsKeyboardFocusWithin && IsActive && !resetScroll;
        _cards.Clear();
        _pendingPreviews.Clear();
        var settings = _vm.Snapshot.Settings;
        _viewMode.Content = settings.View == LibraryView.Grid ? "List view" : "Grid view";
        _viewMode.ToolTip = settings.View == LibraryView.Grid ? "Switch to list view" : "Switch to grid view";
        _notifications.Content = _vm.Notifications.Count == 0 ? "Notifications" : $"Notifications ({_vm.Notifications.Count})";
        AutomationProperties.SetItemStatus(_notifications, $"{_vm.Notifications.Count} notifications");
        _direction.Content = settings.SortDescending ? "↓" : "↑";
        _direction.ToolTip = settings.SortDescending ? "Descending. Switch to ascending" : "Ascending. Switch to descending";
        AutomationProperties.SetName(_direction, _direction.ToolTip.ToString());
        AutomationProperties.SetHelpText(_viewMode, _viewMode.ToolTip.ToString());
        foreach (var pair in _navigation)
        {
            AutomationProperties.SetItemStatus(pair.Value, pair.Key == _section ? "Current section" : "");
            pair.Value.SetResourceReference(Button.BackgroundProperty, pair.Key == _section ? "AccentSurfaceBrush" : "PanelBrush");
            pair.Value.SetResourceReference(Button.ForegroundProperty, pair.Key == _section ? "AccentBrush" : "MutedBrush");
            pair.Value.SetResourceReference(Button.BorderBrushProperty, pair.Key == _section ? "AccentBrush" : "PanelBrush");
        }
        _heading.FontWeight = FontWeights.SemiBold;
        _heading.Text = _section;
        _count.Text = $"SessionDock {AppBuild.Version}   ·   {_sessions.Count} session {(_sessions.Count == 1 ? "window" : "windows")}";
        if (_section == "Apps")
        {
            var future = Ui.Stack(24);
            future.Children.Add(Ui.Text("Published applications are planned", 22));
            Ui.Note(future, "SessionDock currently manages saved PC connections. Cloud workspaces and published applications are planned for later.");
            _content.Content = Ui.Scroll(future);
            return;
        }
        var profiles = _vm.Filtered().ToList();
        _count.Text = $"{profiles.Count} {(profiles.Count == 1 ? "PC" : "PCs")}   ·   " + _count.Text;
        if (profiles.Count == 0)
        {
            var empty = Ui.Stack(20);
            var searching = !string.IsNullOrWhiteSpace(_vm.Query);
            var favorites = _section == "Favorites";
            empty.Children.Add(Ui.Text(searching ? "No matching PCs" : favorites ? "No favorites yet" : "Add your first PC", 22));
            Ui.Note(empty, searching ? "Try a different PC name, host, group or credential label."
                : favorites ? "Select the star on a PC in Devices to keep it here."
                : "Save a computer you have permission to use. Double-click its card when you’re ready to connect.");
            var action = searching ? Ui.Button("Show all results", ClearSearch)
                : favorites ? Ui.Button("Browse devices", () => Navigate("Devices"))
                : Ui.Button("Add PC", () => Edit(null));
            action.HorizontalAlignment = HorizontalAlignment.Left;
            empty.Children.Add(action);
            _content.Content = Ui.Scroll(empty);
            if (restoreFocus) action.Focus();
            return;
        }
        if (settings.View == LibraryView.List)
        {
            ShowList(profiles);
            if (restoreFocus) FocusResult(_selected);
            return;
        }
        var stack = new StackPanel();
        var scroll = Ui.Scroll(stack);
        scroll.Focusable = false;
        var pending = new Queue<(WrapPanel Panel, ConnectionProfile Profile, Expander? Group)>();
        bool scheduled = false;
        var selected = _selected;
        var largeLibrary = profiles.Count > 50;

        void RestoreView()
        {
            if (_content.Content != scroll) return;
            if (priorOffset > 0 && (scroll.ScrollableHeight >= priorOffset || pending.Count == 0))
            {
                scroll.ScrollToVerticalOffset(priorOffset);
                priorOffset = 0;
            }
            if (restoreFocus && (selected is null || _cards.ContainsKey(selected.Value) || pending.Count == 0))
            {
                restoreFocus = false;
                if (IsActive && (Keyboard.FocusedElement is null || _content.IsKeyboardFocusWithin || IsKeyboardFocused) && _selected == selected) FocusResult(selected);
            }
            if (priorOffset == 0) LoadVisiblePreviews(scroll);
        }

        void RenderBatch()
        {
            if (_content.Content != scroll || _exiting) return;
            scheduled = false;
            var started = System.Diagnostics.Stopwatch.StartNew();
            int added = 0;
            while (pending.TryDequeue(out var next))
            {
                if (next.Group?.IsExpanded == false || _cards.ContainsKey(next.Profile.Id)) continue;
                next.Panel.Children.Add(CreateCard(next.Profile));
                // Small libraries remain synchronous. For larger libraries let input and layout run between batches.
                if (largeLibrary && (++added == 24 || started.ElapsedMilliseconds >= 5)) break;
            }
            if (pending.Count > 0)
            {
                scheduled = true;
                Dispatcher.InvokeAsync(RenderBatch, DispatcherPriority.Background);
            }
            else if (scroll.IsLoaded) Dispatcher.InvokeAsync(RestoreView, DispatcherPriority.Loaded);
        }

        void QueueCards(WrapPanel panel, IEnumerable<ConnectionProfile> items, Expander? group)
        {
            foreach (var pc in items) pending.Enqueue((panel, pc, group));
            if (scroll.IsLoaded && !scheduled) RenderBatch();
        }

        if (!settings.GroupConnections)
        {
            var cards = new WrapPanel();
            stack.Children.Add(cards);
            QueueCards(cards, profiles, null);
        }
        else
        {
            var grouped = profiles.ToLookup(p => p.GroupId);
            foreach (var group in _vm.Snapshot.Groups.OrderBy(g => g.Order))
            {
                var items = grouped[group.Id]; if (!items.Any()) continue;
                var expander = new Expander { Header = $"{group.Name}  ·  {items.Count()}", IsExpanded = !string.IsNullOrWhiteSpace(_vm.Query) || group.IsExpanded };
                var cards = new WrapPanel();
                expander.Content = cards;
                if (expander.IsExpanded) QueueCards(cards, items, expander);
                expander.Expanded += (_, _) =>
                {
                    if (cards.Children.Count < items.Count()) QueueCards(cards, items, expander);
                    SetExpanded(group, true);
                };
                expander.Collapsed += (_, _) => SetExpanded(group, false);
                stack.Children.Add(expander);
            }
        }
        scroll.ScrollChanged += (_, e) =>
        {
            if (e.VerticalChange != 0) priorOffset = 0;
            if (priorOffset > 0 || restoreFocus || e.VerticalChange != 0 || e.ViewportHeightChange != 0 || e.ViewportWidthChange != 0 || e.ExtentHeightChange < 0)
                RestoreView();
        };
        scroll.Loaded += (_, _) => RestoreView();
        _content.Content = scroll;
        RenderBatch();
    }
    private void LoadVisiblePreviews(ScrollViewer scroll)
    {
        if (_content.Content != scroll || !_vm.Snapshot.Settings.ScreenshotThumbnails) return;
        for (var index = _pendingPreviews.Count - 1; index >= 0; index--)
        {
            var (id, frame) = _pendingPreviews[index];
            if (!frame.IsVisible || frame.ActualHeight == 0 || !scroll.IsAncestorOf(frame)) continue;
            var y = frame.TranslatePoint(new Point(), scroll).Y;
            if (y >= scroll.ActualHeight || y + frame.ActualHeight <= 0) continue;
            _pendingPreviews.RemoveAt(index);
            LoadPreview(id, frame);
        }
    }
    private void SetExpanded(Group group, bool value) { if (!string.IsNullOrWhiteSpace(_vm.Query)) return; group.IsExpanded = value; Ui.Safe(this, () => _vm.Store.SaveGroup(group)); }
    private PcCard CreateCard(ConnectionProfile profile)
    {
        double width = _vm.Snapshot.Settings.CardSize switch { CardSize.Small => 230, CardSize.Large => 360, _ => 300 };
        var state = _vm.State(profile.Id); var content = new StackPanel();
        var preview = new Grid();
        preview.Children.Add(Preview(profile.Id, (width - 26) * 9 / 16));
        var type = Ui.Text("PC Connection", 11, "MutedBrush");
        type.Margin = new Thickness(7, 3, 7, 3);
        var badge = new Border
        {
            Child = type, CornerRadius = new CornerRadius(4), Margin = new Thickness(7),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            IsHitTestVisible = false
        };
        badge.SetResourceReference(Border.BackgroundProperty, "PanelBrush");
        preview.Children.Add(badge);

        content.Children.Add(preview); var top = new DockPanel(); var favorite = Ui.Button(profile.Favorite ? "★" : "☆", () => ToggleFavorite(profile)); AutomationProperties.SetName(favorite, profile.Favorite ? "Remove favorite" : "Add favorite"); favorite.ToolTip = "Favorite"; DockPanel.SetDock(favorite, Dock.Right); top.Children.Add(favorite);
        var ellipsis = Ui.Button("···", () => { });
        ellipsis.Click += (_, _) =>
        {
            var actions = Actions(profile);
            actions.PlacementTarget = ellipsis;
            actions.IsOpen = true;
        };
        AutomationProperties.SetName(ellipsis, "Connection actions"); ellipsis.ToolTip = "Connection actions";
        DockPanel.SetDock(ellipsis, Dock.Right); top.Children.Add(ellipsis);
        foreach (var action in new[] { favorite, ellipsis }) { action.Width = 32; action.MinHeight = 32; action.Height = 32; action.Padding = new Thickness(0); action.Margin = new Thickness(4, 0, 0, 0); }
        top.Margin = new Thickness(0, 12, 0, 4); var name = Ui.Text(profile.DisplayName, 18); name.FontWeight = FontWeights.SemiBold; name.VerticalAlignment = VerticalAlignment.Center; name.Margin = new Thickness(0); top.Children.Add(name); content.Children.Add(top);
        var label = _vm.CredentialLabel(profile.CredentialId);
        content.Children.Add(Ui.Text(label, 12, "MutedBrush"));
        var status = Ui.Text(state.ToString(), 12, state == SessionState.Connected ? "AccentBrush" : "MutedBrush");
        status.Margin = new Thickness(0, 8, 0, 2);
        content.Children.Add(status);
        var card = new PcCard
        {
            Width = width, Margin = new Thickness(0, 0, 14, 14), CornerRadius = new CornerRadius(12),
            Child = content, Focusable = true, ContextMenu = new ContextMenu()
        };
        _cards[profile.Id] = card;
        UpdateSelection(card, profile.Id);
        AutomationProperties.SetName(card, $"{profile.DisplayName}, {state}, {label}");
        AutomationProperties.SetHelpText(ellipsis, $"Actions for {profile.DisplayName}");
        AutomationProperties.SetHelpText(favorite, profile.DisplayName);
        AutomationProperties.SetHelpText(card, "Press Enter to open the session or F2 to edit this PC.");
        KeyboardNavigation.SetIsTabStop(card, true);
        card.GotKeyboardFocus += (_, _) =>
        {
            var previous = _selected;
            _selected = profile.Id;
            if (previous is { } old && _cards.TryGetValue(old, out var other)) UpdateSelection(other, old);
            UpdateSelection(card, profile.Id);
        };
        card.MouseLeftButtonDown += (_, e) =>
        {
            if (InsideButton(e.OriginalSource as DependencyObject)) return;
            card.Focus();
            if (e.ClickCount == 2) Connect(profile);
        };
        card.ContextMenuOpening += (_, _) =>
        {
            card.Focus();
            card.ContextMenu = Actions(profile);
        };
        card.KeyDown += (_, e) =>
        {
            if (!card.IsKeyboardFocused || Keyboard.Modifiers != ModifierKeys.None) return;
            if (e.Key == Key.Enter) Connect(profile);
            else if (e.Key == Key.F2) Edit(profile);
            else if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down)
            {
                var direction = e.Key switch
                {
                    Key.Left => FocusNavigationDirection.Left,
                    Key.Right => FocusNavigationDirection.Right,
                    Key.Up => FocusNavigationDirection.Up,
                    _ => FocusNavigationDirection.Down
                };
                card.MoveFocus(new TraversalRequest(direction));
            }
            else return;
            e.Handled = true;
        };
        return card;
    }
    private sealed class PcCard : Border
    {
        protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);
    }
    private void UpdateSelection(Border card, Guid id)
    {
        bool selected = _selected == id;
        int border = selected ? 2 : 1;
        int bottom = _vm.State(id) == SessionState.Connected ? 4 : border;
        card.BorderThickness = new Thickness(border, border, border, bottom);
        card.Padding = new Thickness(13 - border, 13 - border, 13 - border, 13 - bottom);
        card.SetResourceReference(Border.BorderBrushProperty, selected || bottom == 4 ? "AccentBrush" : "BorderBrush");
        card.SetResourceReference(Border.BackgroundProperty, selected ? "AccentSurfaceBrush" : "PanelBrush");
        AutomationProperties.SetItemStatus(card, selected ? "Selected" : "");
    }
    private Border Preview(Guid id, double height)
    {
        var frame = new Border { Height = height, CornerRadius = new CornerRadius(6), Background = Ui.Brush("InputBrush"), ClipToBounds = true };
        var fallback = new Grid();
        var monitor = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        monitor.Children.Add(new Border { Width = 74, Height = 46, BorderBrush = Ui.Brush("MutedBrush"), BorderThickness = new Thickness(3), CornerRadius = new CornerRadius(4), Child = new Border { Margin = new Thickness(6), Background = Ui.Brush("PanelBrush") } });
        monitor.Children.Add(new Border { Width = 4, Height = 9, Background = Ui.Brush("MutedBrush") });
        monitor.Children.Add(new Border { Width = 32, Height = 3, Background = Ui.Brush("MutedBrush"), CornerRadius = new CornerRadius(2) });
        fallback.Children.Add(monitor); frame.Child = fallback;
        frame.ToolTip = _vm.Snapshot.Settings.ScreenshotThumbnails ? "No saved preview yet. A usable remote image is saved when a signed-in session ends; some renderers cannot provide one." : "Previews are off. Enable Save last-session previews in Settings → Personalization.";
        AutomationProperties.SetName(frame, "Computer illustration; no saved preview");
        if (_vm.Snapshot.Settings.ScreenshotThumbnails) _pendingPreviews.Add((id, frame));
        return frame;
    }
    private void LoadPreview(Guid id, Border frame)
    {
        var saved = _vm.Previews.Load(id);
        if (saved is null) return;
        try
        {
            using var stream = new MemoryStream(saved.Png);
            var bitmap = new BitmapImage(); bitmap.BeginInit(); bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.DecodePixelWidth = 480; bitmap.StreamSource = stream; bitmap.EndInit(); bitmap.Freeze();
            var grid = new Grid(); grid.Children.Add(new Image { Source = bitmap, Stretch = Stretch.Uniform });
            string label = "Last session · " + saved.CapturedAt.ToLocalTime().ToString("g");
            grid.Children.Add(new Border { VerticalAlignment = VerticalAlignment.Bottom, Background = new SolidColorBrush(Color.FromArgb(220, 24, 28, 28)), Padding = new Thickness(5), Child = new TextBlock { Text = label, FontSize = 10, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap } });
            frame.Child = grid; frame.ToolTip = label + ". Saved image, not a live view.";
            AutomationProperties.SetName(frame, label + "; saved image, not a live view");
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or ArgumentException or System.Runtime.InteropServices.COMException)
        { /* Corrupt or unsupported image retains the illustration. */ }
        finally { CryptographicOperations.ZeroMemory(saved.Png); }
    }
    private void ShowList(List<ConnectionProfile> profiles)
    {
        var grid = new DataGrid
        {
            AutoGenerateColumns = false, IsReadOnly = true, CanUserAddRows = false,
            CanUserSortColumns = false, CanUserResizeRows = false,
            SelectionMode = DataGridSelectionMode.Single, HeadersVisibility = DataGridHeadersVisibility.Column,
            MinRowHeight = 42, FontSize = 13, Margin = new Thickness(3, 0, 3, 4),
            Background = Ui.Brush("PanelBrush"), Foreground = Ui.Brush("TextBrush"),
            RowBackground = Ui.Brush("PanelBrush"), AlternatingRowBackground = Ui.Brush("InputBrush"),
            GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
            HorizontalGridLinesBrush = Ui.Brush("BorderBrush"), BorderBrush = Ui.Brush("BorderBrush")
        };
        AutomationProperties.SetName(grid, "Saved PCs");
        AutomationProperties.SetHelpText(grid, "Sort using the toolbar. Press Enter to connect or F2 to edit.");
        var headers = new Style(typeof(DataGridColumnHeader), (Style)FindResource(typeof(DataGridColumnHeader)));
        headers.Setters.Add(new Setter(PaddingProperty, new Thickness(8, 10, 8, 10)));
        headers.Setters.Add(new Setter(FontWeightProperty, FontWeights.SemiBold));
        grid.ColumnHeaderStyle = headers;
        var text = new Style(typeof(TextBlock));
        text.Setters.Add(new Setter(MarginProperty, new Thickness(7, 5, 7, 5)));
        text.Setters.Add(new Setter(VerticalAlignmentProperty, VerticalAlignment.Center));
        text.Setters.Add(new Setter(TextBlock.TextWrappingProperty, TextWrapping.NoWrap));
        text.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
        text.Setters.Add(new Setter(ToolTipProperty, new Binding("Text") { RelativeSource = RelativeSource.Self }));
        // Keep one sort order for both views, including the actual timestamp behind Last connected.
        foreach (var (title, field, weight, minimum) in new[]
        {
            ("Name", nameof(LibraryRow.Name), 93, 82),
            ("Host", nameof(LibraryRow.Host), 158, 115),
            ("Group", nameof(LibraryRow.Group), 103, 86),
            ("Credential", nameof(LibraryRow.Credential), 126, 98),
            ("Status", nameof(LibraryRow.Status), 106, 102),
            ("Last connected", nameof(LibraryRow.LastConnected), 115, 115)
        })
        {
            grid.Columns.Add(new DataGridTextColumn
            {
                Header = title, Binding = new Binding(field), ElementStyle = text,
                Width = new DataGridLength(weight, DataGridLengthUnitType.Star), MinWidth = minimum
            });
        }
        grid.FrozenColumnCount = 1;
        var rows = profiles.Select(p => new LibraryRow(p, p.DisplayName, p.Endpoint, _vm.GroupName(p.GroupId), _vm.CredentialLabel(p.CredentialId), _vm.State(p.Id).ToString(), p.LastConnectedAt?.ToLocalTime().ToString("g") ?? "Never")).ToList(); grid.ItemsSource = rows;
        grid.SelectedItem = rows.FirstOrDefault(row => row.Profile.Id == _selected);
        grid.SelectionChanged += (_, _) => { if (grid.SelectedItem is LibraryRow row) _selected = row.Profile.Id; };
        grid.Loaded += (_, _) => { if (grid.SelectedItem is LibraryRow row) grid.ScrollIntoView(row); };
        grid.PreviewMouseRightButtonDown += (_, e) =>
        {
            var target = e.OriginalSource as DependencyObject;
            while (target is not null && target is not DataGridRow) target = target is Visual ? VisualTreeHelper.GetParent(target) : LogicalTreeHelper.GetParent(target);
            if (target is DataGridRow selectedRow) { selectedRow.IsSelected = true; selectedRow.Focus(); }
        };
        grid.MouseDoubleClick += (_, e) =>
        {
            var target = e.OriginalSource as DependencyObject;
            while (target is not null && target is not DataGridRow) target = target is Visual ? VisualTreeHelper.GetParent(target) : LogicalTreeHelper.GetParent(target);
            if (target is DataGridRow { Item: LibraryRow row }) Connect(row.Profile);
        };
        grid.PreviewKeyDown += (_, e) =>
        {
            if (grid.SelectedItem is not LibraryRow row || Keyboard.Modifiers != ModifierKeys.None) return;
            if (e.Key == Key.Enter) Connect(row.Profile);
            else if (e.Key == Key.F2) Edit(row.Profile);
            else return;
            e.Handled = true;
        };
        grid.ContextMenuOpening += (_, e) => { if (grid.SelectedItem is LibraryRow row) grid.ContextMenu = Actions(row.Profile); else e.Handled = true; };
        grid.ContextMenu = new ContextMenu(); _content.Content = grid;
    }
    private static bool InsideButton(DependencyObject? target)
    {
        while (target is not null)
        {
            if (target is System.Windows.Controls.Primitives.ButtonBase) return true;
            if (target is Border border && border.Focusable) return false;
            target = target is System.Windows.Media.Visual ? VisualTreeHelper.GetParent(target) : LogicalTreeHelper.GetParent(target);
        }
        return false;
    }
    private sealed record LibraryRow(ConnectionProfile Profile, string Name, string Host, string Group, string Credential, string Status, string LastConnected);
    private ContextMenu Actions(ConnectionProfile profile)
    {
        var menu = new ContextMenu();
        menu.Items.Add(Item(_sessions.ContainsKey(profile.Id) ? "Focus session" : "Connect", () => Connect(profile)));
        if (_vm.State(profile.Id) is SessionState.Disconnected or SessionState.Failed)
            menu.Items.Add(Item("Use different credentials…", () => Connect(profile, promptForPcCredentials: true)));
        var edit = Item("Edit", () => Edit(profile)); edit.InputGestureText = "F2";
        menu.Items.Add(edit);
        menu.Items.Add(Item("Duplicate", () => { var copy = profile.DeepClone(); copy.Id = Guid.NewGuid(); copy.CreatedAt = DateTimeOffset.UtcNow; copy.LastConnectedAt = null; copy.FriendlyName = profile.DisplayName + " copy"; Edit(copy); }));
        menu.Items.Add(Item(profile.Favorite ? "Remove favorite" : "Favorite", () => ToggleFavorite(profile)));
        var move = new MenuItem { Header = "Move to group" }; foreach (var group in _vm.Snapshot.Groups) move.Items.Add(Item(group.Name, () => Ui.Safe(this, () => { var changed = profile.DeepClone(); changed.GroupId = group.Id; _vm.Store.SaveConnection(changed); _vm.Reload(); }))); menu.Items.Add(move); menu.Items.Add(Item("Export RDP…", () => ExportRdp(profile))); menu.Items.Add(new Separator()); menu.Items.Add(Item("Delete profile", () => { if (Ui.Confirm(this, $"Remove {profile.DisplayName} from your library? The remote PC and any open session are unchanged.")) Ui.Safe(this, () => { _vm.ClearPcPreview(profile.Id); _vm.Store.DeleteConnection(profile.Id); _vm.Reload(); }); })); return menu;
    }
    private void ToggleFavorite(ConnectionProfile profile) => Ui.Safe(this, () => { var changed = profile.DeepClone(); changed.Favorite = !changed.Favorite; _vm.Store.SaveConnection(changed); _vm.Reload(); });
    private void Edit(ConnectionProfile? profile) => Ui.Safe(this, () =>
    {
        var adding = profile is null || !_vm.Snapshot.Connections.Any(p => p.Id == profile.Id);
        if (new PcEditor(this, _vm, profile).ShowDialog() == true && adding)
        {
            if (_section != "Devices") Navigate("Devices");
            if (_search.Text.Length > 0) ClearSearch();
        }
    });
    private void AddGroup() { var name = Ui.Ask(this, "Add group", "Group name"); if (name is not null) Ui.Safe(this, () => { _vm.Store.SaveGroup(new Group { Name = name, Order = _vm.Snapshot.Groups.Count }); _vm.Reload(); }); }
    public void Connect(ConnectionProfile profile, bool promptForPcCredentials = false) => Ui.Safe(this, () =>
    {
        if (_sessions.TryGetValue(profile.Id, out var existing))
        {
            existing.Show();
            if (existing.WindowState == WindowState.Minimized) existing.WindowState = WindowState.Normal;
            existing.Activate();
            if (promptForPcCredentials) existing.UseDifferentCredentials();
            return;
        }
        var session = new SessionWindow(_vm, profile, promptForPcCredentials);
        _sessions.Add(profile.Id, session);
        _vm.OpenSessionCount = _sessions.Count;
        session.Closed += (_, _) =>
        {
            _sessions.Remove(profile.Id);
            _vm.OpenSessionCount = _sessions.Count;
            _vm.SetSessionState(profile.Id, SessionState.Disconnected, "Session closed");
        };
        try { session.Show(); }
        catch
        {
            _sessions.Remove(profile.Id);
            _vm.OpenSessionCount = _sessions.Count;
            session.CloseWithoutPrompt();
            throw;
        }
        Refresh();
    });
    private void OpenSettings() => Ui.Safe(this, () => { new SettingsWindow(this, _vm).ShowDialog(); App.ApplyTheme(_vm.Snapshot.Settings.Theme); Refresh(); ConfigureTray(); });
    private void ShowNotifications()
    {
        var dialog = new Window { Title = "SessionDock notifications", Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner, Width = 500, Height = 360 };
        Ui.FitToWorkArea(dialog);
        var content = new DockPanel { Margin = new Thickness(16) };
        var actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
        DockPanel.SetDock(actions, Dock.Bottom);
        content.Children.Add(actions);
        var notices = Ui.Stack(6);
        if (_vm.Notifications.Count == 0) notices.Children.Add(Ui.Text("You're all caught up.", 18));
        else
        {
            var current = _vm.Notifications.ToList();
            foreach (var text in current) notices.Children.Add(Ui.Text(text));
            actions.Children.Add(Ui.Button("Dismiss all", () =>
            {
                foreach (var notice in current) _vm.Notifications.Remove(notice);
                _vm.NotificationsChanged();
                dialog.Close();
            }));
        }
        var close = Ui.Button("Close", dialog.Close); close.IsCancel = true;
        actions.Children.Add(close);
        if (_vm.Snapshot.Settings.SmartTips) Ui.Note(notices, "Press Ctrl+F to find a PC. Press Down to select a result, then Enter to connect or F2 to edit.");
        content.Children.Add(Ui.Scroll(notices));
        dialog.Content = content;
        dialog.ShowDialog();
    }
    private void ImportRdp() => Ui.Safe(this, () =>
    {
        var pick = new OpenFileDialog { Filter = "Remote Desktop files (*.rdp)|*.rdp", Multiselect = false }; if (pick.ShowDialog(this) != true) return;
        if (new FileInfo(pick.FileName).Length > 2_097_152) throw new FormatException("RDP imports are limited to 2 MiB on disk.");
        var review = RdpFileCodec.Review(File.ReadAllText(pick.FileName));
        var dialog = new Window
        {
            Owner = this, Title = "Review RDP import", Width = 660, Height = 530, MinHeight = 380,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        var root = new DockPanel();
        var actions = Ui.Footer(root, () => dialog.DialogResult = true, () => dialog.DialogResult = false);
        DockPanel.SetDock(actions, Dock.Bottom);
        var next = (Button)actions.Children[1];
        next.IsEnabled = review.IsValid;
        next.Content = "Review PC settings";
        AutomationProperties.SetName(next, (string)next.Content);
        var panel = Ui.Stack();
        panel.Children.Add(Ui.Text(review.IsValid ? review.Draft.Endpoint : "This file needs corrections", 22));
        Ui.Note(panel, "Review the settings before saving. Importing does not connect, run programs or save passwords.");
        if (review.Username.Length > 0 || review.Domain.Length > 0)
            Ui.Note(panel, "The file includes account information. You can select your own credentials on the next screen.");
        if (review.RequestedGatewayHost.Length > 0)
            Ui.Note(panel, "Gateway requested — " + review.RequestedGatewayHost);
        Ui.Note(panel, "Requested sharing — " + Ui.ReviewSharing(review.RequestedRedirection) + ".");
        var redirect = Ui.Check("Allow these sharing requests for this PC", false, panel, review.HasRequestedRedirection);
        if (review.Issues.Count > 0) panel.Children.Add(Ui.Text("Settings to review", 18));
        foreach (var issue in review.Issues.OrderByDescending(item => item.IsError))
            panel.Children.Add(Ui.Text($"{issue.Property} — {issue.Message}", 13, issue.IsError ? "ErrorBrush" : "MutedBrush"));
        root.Children.Add(Ui.Scroll(panel));
        dialog.Content = root;
        Ui.FitToWorkArea(dialog);
        if (dialog.ShowDialog() == true)
        {
            Guid? gatewayId = null; GatewayProfile? stagedGateway = null;
            if (!string.IsNullOrWhiteSpace(review.RequestedGatewayHost))
            {
                if (!Ui.Confirm(this, $"This file requests RD Gateway '{review.RequestedGatewayHost}'. Create that gateway entry and use it for this PC? Cancel stops the import.")) return;
                stagedGateway = new GatewayProfile { Label = review.RequestedGatewayHost, Host = review.RequestedGatewayHost }; gatewayId = stagedGateway.Id;
            }
            new PcEditor(this, _vm, review.Accept(redirect.IsChecked == true, gatewayId), stagedGateway).ShowDialog(); Refresh();
        }
    });
    private void ExportRdp(ConnectionProfile profile) => Ui.Safe(this, () => { var pick = new SaveFileDialog { Filter = "Remote Desktop files (*.rdp)|*.rdp", FileName = "Connection.rdp" }; if (pick.ShowDialog(this) == true) File.WriteAllText(pick.FileName, RdpFileCodec.Export(profile, _vm.Snapshot.Gateways.FirstOrDefault(g => g.Id == profile.GatewayId)), System.Text.Encoding.Unicode); });
    private void ConfigureTray()
    {
        if (_exiting || !_vm.Snapshot.Settings.TrayEnabled) { DisposeTray(); return; }
        if (_tray is null)
        {
            try { if (Environment.ProcessPath is { } exe) _trayIcon = System.Drawing.Icon.ExtractAssociatedIcon(exe); }
            catch (Exception e) when (e is ArgumentException or IOException or System.ComponentModel.Win32Exception)
            { /* The default icon keeps the library reachable even on an unsupported launch path. */ }
            _tray = new Forms.NotifyIcon { Icon = _trayIcon ?? System.Drawing.SystemIcons.Application, Text = "SessionDock", Visible = true };
            _tray.DoubleClick += (_, _) => Dispatcher.Invoke(ShowLibrary);
        }
        _tray.ContextMenuStrip?.Dispose(); var menu = new Forms.ContextMenuStrip(); menu.Items.Add("Open library", null, (_, _) => Dispatcher.Invoke(ShowLibrary)); foreach (var profile in _vm.Snapshot.Connections.Where(c => c.Favorite).Take(15)) menu.Items.Add(profile.DisplayName, null, (_, _) => Dispatcher.Invoke(() => Connect(profile))); menu.Items.Add(new Forms.ToolStripSeparator()); menu.Items.Add("Exit SessionDock", null, (_, _) => Dispatcher.Invoke(ExitApp)); _tray.ContextMenuStrip = menu;
    }
    private void DisposeTray()
    {
        _tray?.ContextMenuStrip?.Dispose();
        _tray?.Dispose(); _tray = null;
        _trayIcon?.Dispose(); _trayIcon = null;
    }
    internal void ShowLibrary()
    {
        if (_exiting) return;
        if (!IsEnabled)
        {
            OwnedWindows.OfType<Window>().LastOrDefault(w => w.IsVisible && w.IsEnabled)?.Activate();
            return;
        }
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }
    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_exiting) return;
        e.Cancel = true;
        if (_vm.Snapshot.Settings.TrayEnabled) { Hide(); return; }
        ExitApp();
    }
    private void ExitApp()
    {
        if (_sessions.Count > 0 && !Ui.Confirm(this, $"Exit and disconnect {_sessions.Count} session window(s)? This disconnects without signing out remote users.")) return;
        _exiting = true; foreach (var session in _sessions.Values.ToArray()) session.CloseWithoutPrompt(); DisposeTray(); System.Windows.Application.Current.Shutdown();
    }
}
