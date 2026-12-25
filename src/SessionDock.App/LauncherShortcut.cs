using System.Runtime.InteropServices;
using System.Windows.Interop;
using SessionDock.App.Views;

namespace SessionDock.App;

internal sealed class LauncherShortcut : IDisposable
{
    public static readonly string[] Options = ["None", "Ctrl+Alt+D", "Ctrl+Alt+R", "Ctrl+Alt+S", "Ctrl+Alt+L"];
    private readonly MainWindow _window;
    private readonly HwndSource _source;
    private readonly IntPtr _handle;
    private int _activeId;
    public string Current { get; private set; } = "";

    public LauncherShortcut(MainWindow window)
    {
        _window = window;
        _handle = new WindowInteropHelper(window).Handle;
        _source = HwndSource.FromHwnd(_handle);
        _source.AddHook(OnMessage);
    }

    public bool TryChange(string value)
    {
        if (value == Current) return true;
        int id = Array.IndexOf(Options, value);
        if (value.Length > 0)
        {
            // Register the replacement first. Conflicts leave the old shortcut working.
            const uint ctrlAltNoRepeat = 0x4003;
            if (id <= 0 || !RegisterHotKey(_handle, id, ctrlAltNoRepeat, value[^1])) return false;
        }
        if (_activeId > 0) UnregisterHotKey(_handle, _activeId);
        _activeId = value.Length == 0 ? 0 : id;
        Current = value;
        return true;
    }

    private IntPtr OnMessage(IntPtr hwnd, int message, IntPtr id, IntPtr data, ref bool handled)
    {
        const int wmHotkey = 0x0312;
        if (message == wmHotkey && _activeId != 0 && id == _activeId)
        {
            handled = true;
            _window.ShowLibrary();
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        if (_activeId > 0) UnregisterHotKey(_handle, _activeId);
        if (!_source.IsDisposed) _source.RemoveHook(OnMessage);
    }

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hwnd, int id);
}
