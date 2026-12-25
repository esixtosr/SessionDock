using System.ComponentModel;
using System.Windows.Forms.Integration;
using SessionDock.Rdp.Windows;

internal static class WpfHostProbe
{
    public static bool Run()
    {
        // Exercise the same WPF parent, detach and retry sequence as the session window.
        // No destination, password or call to Connect is required for activation.
        using var host = new WindowsFormsHost();
        var window = new System.Windows.Window
        {
            Content = host, Width = 640, Height = 440, ShowInTaskbar = false,
            Title = "SessionDock WPF control activation check"
        };
        try
        {
            window.Show();
            for (int attempt = 0; attempt < 3; attempt++)
            {
                host.Visibility = System.Windows.Visibility.Visible;
                host.UpdateLayout();
                using var control = new RdpSessionControl();
                ((ISupportInitialize)control).BeginInit();
                host.Child = control;
                ((ISupportInitialize)control).EndInit();
                host.UpdateLayout();
                if (control.ControlVersion == "Not activated" || !control.CanFullScreen ||
                    control.State != SessionDock.Core.SessionState.Disconnected || !control.IsHandleCreated)
                    throw new InvalidOperationException("Control was not activated in its WPF parent.");
                host.Child = null;
                host.Visibility = System.Windows.Visibility.Collapsed;
                window.UpdateLayout();
            }
            Console.WriteLine("PASS: activated and detached three independent controls in one WPF host without connecting.");
            return true;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"FAIL: WPF control activation or retry, {ex.GetType().Name}, 0x{ex.HResult:X8}.");
            return false;
        }
        finally { window.Close(); }
    }
}
