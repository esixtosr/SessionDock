using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using SessionDock.App.Views;
using SessionDock.App.ViewModels;
using SessionDock.Core;

namespace SessionDock.App;

public partial class App : System.Windows.Application
{
    private Mutex? _singleInstance;
    private LibraryViewModel? _library;
    private EventWaitHandle? _activation;
    private RegisteredWaitHandle? _wait;
    internal LauncherShortcut Shortcut { get; private set; } = null!;
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            var data = ResolveDataDirectory(e.Args);
            string mutexName = "Local\\SessionDock.Library";
            if (e.Args.Length > 0) mutexName += ".UiTest." + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(data)))[..20];
            _singleInstance = new Mutex(true, mutexName, out var created);
            _activation = new EventWaitHandle(false, EventResetMode.AutoReset, mutexName + ".Activate");
            if (!created) { _activation.Set(); Shutdown(); return; }
            Directory.CreateDirectory(data);
            _library = new LibraryViewModel(data);
            ApplyTheme(_library.Snapshot.Settings.Theme);
            var window = new MainWindow(_library);
            MainWindow = window;
            window.Show();
            _wait = ThreadPool.RegisterWaitForSingleObject(_activation, (_, _) =>
                Dispatcher.InvokeAsync(window.ShowLibrary), null, Timeout.Infinite, false);
            Shortcut = new LauncherShortcut(window);
            if (!Shortcut.TryChange(_library.Snapshot.Settings.QuickLauncherHotkey ?? ""))
            {
                _library.Notifications.Insert(0, "Windows couldn’t register the Quick Launcher shortcut. Choose another in Settings → Keyboard.");
                _library.NotificationsChanged();
            }
            SystemParameters.StaticPropertyChanged += OnDisplaySettingsChanged;
            if (e.Args.Length == 0 && _library.Snapshot.Settings.NewVersionNotices) _ = CheckOnStartupAsync(_library);
        }
        catch (Exception ex) { MessageBox.Show($"SessionDock could not open its local library. Your existing files were retained.\n\n{ex.Message}", "SessionDock", MessageBoxButton.OK, MessageBoxImage.Error); Shutdown(1); }
    }
    private void OnDisplaySettingsChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.HighContrast) && _library != null)
        {
            ApplyTheme(_library.Snapshot.Settings.Theme);
            _library.PreviewChanged();
        }
    }
    private static async System.Threading.Tasks.Task CheckOnStartupAsync(LibraryViewModel library)
    {
        var update = await AppBuild.CheckForUpdatesAsync();
        if (update.Available && library.Snapshot.Settings.NewVersionNotices)
        {
            library.Notifications.Insert(0, update.Message);
            library.NotificationsChanged();
        }
    }
    private static string ResolveDataDirectory(string[] arguments)
    {
        if (arguments.Length == 0) return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SessionDock");
        if (arguments.Length != 2 || arguments[0] != "--ui-test-data" || !Path.IsPathFullyQualified(arguments[1])) throw new ArgumentException("The only supported launch argument is --ui-test-data followed by an absolute SessionDock-UiTest-* directory below the temporary directory.");
        var data = Path.GetFullPath(arguments[1]).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var temp = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (!data.StartsWith(temp + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !Path.GetFileName(data).StartsWith("SessionDock-UiTest-", StringComparison.Ordinal)) throw new ArgumentException("UI test storage must be a SessionDock-UiTest-* directory below the Windows temporary directory.");
        for (var ancestor = new DirectoryInfo(data); ancestor is not null && !string.Equals(ancestor.FullName.TrimEnd(Path.DirectorySeparatorChar), temp, StringComparison.OrdinalIgnoreCase); ancestor = ancestor.Parent)
            if (ancestor.Exists && (ancestor.Attributes & FileAttributes.ReparsePoint) != 0) throw new ArgumentException("UI test storage cannot traverse directory links.");
        return data;
    }
    public static void ApplyTheme(AppTheme theme)
    {
        var resources = Current.Resources;
        if (SystemParameters.HighContrast)
        {
            resources["OnAccentBrush"] = SystemColors.HighlightTextBrush;
            resources["ErrorBrush"] = SystemColors.WindowTextBrush;
            resources["WindowBrush"] = SystemColors.WindowBrush; resources["PanelBrush"] = SystemColors.WindowBrush;
            resources["InputBrush"] = SystemColors.WindowBrush; resources["TextBrush"] = SystemColors.WindowTextBrush;
            resources["MutedBrush"] = SystemColors.WindowTextBrush; resources["AccentBrush"] = SystemColors.HighlightBrush;
            resources["BorderBrush"] = SystemColors.WindowTextBrush; resources["HoverBrush"] = SystemColors.ControlBrush; resources["AccentSurfaceBrush"] = SystemColors.ControlBrush;
            return;
        }
        bool light = theme == AppTheme.Light || theme == AppTheme.System && IsSystemLight();
        resources["OnAccentBrush"] = light ? Brushes.White : new SolidColorBrush(Color.FromRgb(6, 32, 31));
        resources["ErrorBrush"] = new SolidColorBrush(light ? Color.FromRgb(165, 36, 25) : Color.FromRgb(255, 180, 170));
        string[] keys = ["WindowBrush", "PanelBrush", "InputBrush", "TextBrush", "MutedBrush", "AccentBrush", "BorderBrush", "HoverBrush", "AccentSurfaceBrush"];
        string[] colors = light ? ["#F1F5F9", "#FFFFFF", "#F4F7FA", "#17263B", "#4C6077", "#006D60", "#B4C4D4", "#E2ECF3", "#DBF3EC"] : ["#070D1B", "#101B2D", "#17253A", "#E5EDF7", "#A4B2C8", "#52E0C4", "#2A3B53", "#20324A", "#123C3C"];
        for (int i = 0; i < keys.Length; i++) resources[keys[i]] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors[i]));
    }
    private static bool IsSystemLight()
    {
        using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize");
        return key?.GetValue("AppsUseLightTheme") is not int mode || mode != 0;
    }
    protected override void OnExit(ExitEventArgs e)
    {
        SystemParameters.StaticPropertyChanged -= OnDisplaySettingsChanged;
        Shortcut?.Dispose();
        _wait?.Unregister(null);
        _activation?.Dispose();
        _library?.Dispose();
        _singleInstance?.Dispose();
        base.OnExit(e);
    }
}
