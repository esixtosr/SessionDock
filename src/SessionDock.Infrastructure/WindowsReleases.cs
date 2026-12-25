using System.Text.Json;
using System.Text.RegularExpressions;

namespace SessionDock.Infrastructure;

/// <summary>Checks public metadata only. Opening the download page is a separate user action.</summary>
public static class WindowsReleases
{
    private static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    {
        Timeout = TimeSpan.FromSeconds(10),
        MaxResponseContentBufferSize = 2 * 1024 * 1024,
        DefaultRequestHeaders = { { "User-Agent", "SessionDock" }, { "Accept", "application/vnd.github+json" } }
    };

    public static async Task<string?> CheckAsync(string currentVersion)
    {
        var json = await Client.GetStringAsync("https://api.github.com/repos/esixtosr/SessionDock/releases?per_page=30").ConfigureAwait(false);
        return FindUpdate(json, currentVersion);
    }

    // Only this project's numbered Windows previews and stable releases are eligible.
    private static Version? Order(string value)
    {
        var match = Regex.Match(value, @"\A([0-9]+\.[0-9]+\.[0-9]+)(?:-preview\.([0-9]+))?\z");
        if (!match.Success || !Version.TryParse(match.Groups[1].Value, out var version)) return null;
        int revision = int.MaxValue;
        if (match.Groups[2].Success && !int.TryParse(match.Groups[2].Value, out revision)) return null;
        return new Version(version.Major, version.Minor, version.Build, revision);
    }

    public static string? FindUpdate(string json, string currentVersion)
    {
        var current = Order(currentVersion) ?? throw new FormatException("Unknown local version.");
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Array) throw new JsonException();
        Version? best = null;
        string? result = null;
        foreach (var release in document.RootElement.EnumerateArray())
        {
            if (release.ValueKind != JsonValueKind.Object ||
                !release.TryGetProperty("draft", out var draft) || draft.ValueKind != JsonValueKind.False ||
                !release.TryGetProperty("tag_name", out var tag) || tag.ValueKind != JsonValueKind.String ||
                tag.GetString() is not { Length: > 1 and <= 64 } name || name[0] != 'v' ||
                Order(name[1..]) is not { } version || (best is not null && version <= best) ||
                !release.TryGetProperty("assets", out var files) || files.ValueKind != JsonValueKind.Array) continue;
            if (!files.EnumerateArray().Any(file => file.ValueKind == JsonValueKind.Object &&
                file.TryGetProperty("name", out var filename) && filename.ValueKind == JsonValueKind.String &&
                filename.GetString() == $"SessionDock-{name}-win-x64.zip" &&
                file.TryGetProperty("state", out var state) && state.ValueKind == JsonValueKind.String &&
                state.GetString() == "uploaded")) continue;
            best = version;
            result = name[1..];
        }
        if (best is null) throw new FormatException("No published Windows downloads were found.");
        return best > current ? result : null;
    }
}
