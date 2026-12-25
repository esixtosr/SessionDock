using SessionDock.Infrastructure;

namespace SessionDock.Tests;

public class UpdateTests
{
    private static string Releases(params string[] tags) => System.Text.Json.JsonSerializer.Serialize(tags.Select(tag => new
    {
        draft = false, tag_name = tag,
        assets = new[] { new { name = $"SessionDock-{tag}-win-x64.zip", state = "uploaded" } }
    }));

    [Fact]
    public void ComparesPreviewsNumericallyAndPrefersTheFinalRelease()
    {
        var data = Releases("v0.1.0-preview.10", "v0.1.0-preview.9", "v2.0.0-rc.9");
        Assert.Equal("0.1.0-preview.10", WindowsReleases.FindUpdate(data, "0.1.0-preview.6"));
        Assert.Null(WindowsReleases.FindUpdate(data, "0.1.0-preview.10"));
        Assert.Null(WindowsReleases.FindUpdate(data, "0.1.0"));
        Assert.Equal("0.1.0", WindowsReleases.FindUpdate(Releases("v0.1.0"), "0.1.0-preview.10"));
    }

    [Theory]
    [InlineData("false", "true")]
    [InlineData("uploaded", "pending")]
    [InlineData("win-x64", "source")]
    public void RejectsDraftsIncompleteUploadsAndSourceOnlyReleases(string from, string to)
    {
        var data = Releases("v1.0.0").Replace(from, to);
        Assert.Throws<FormatException>(() => WindowsReleases.FindUpdate(data, "0.1.0-preview.6"));
    }
}
