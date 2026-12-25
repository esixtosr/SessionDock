using System.Reflection;

namespace SessionDock.App;

internal static class AppBuild
{
    private static readonly string Information = typeof(AppBuild).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "Unknown";
    public static string Version => Information.Split('+')[0];
    public static string Build => Information.Contains('+') ? Information.Split('+', 2)[1] : "Local build";
    public const string DownloadsUrl = "https://github.com/esixtosr/SessionDock/releases";
    public static async System.Threading.Tasks.Task<(string Message, bool Available)> CheckForUpdatesAsync()
    {
        try
        {
            var update = await Infrastructure.WindowsReleases.CheckAsync(Version);
            return update is null
                ? ("No newer Windows download found.", false)
                : ($"SessionDock {update} is available. Open Settings → About → Open downloads.", true);
        }
        catch (Exception ex) when (ex is System.Net.Http.HttpRequestException or OperationCanceledException or
            System.Text.Json.JsonException or FormatException)
        {
            return ("Couldn’t check GitHub. Try again later or open downloads.", false);
        }
    }

    public static string Details => $"SessionDock {Version}\nBuild: {Build}\nWindows: {Environment.OSVersion.Version}\nArchitecture: {System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture}\nRuntime: {Environment.Version}";
}
