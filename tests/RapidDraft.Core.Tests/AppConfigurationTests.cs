using RapidDraft.Core.Settings;
using Xunit;

namespace RapidDraft.Core.Tests;

public class AppConfigurationTests : IDisposable
{
    private readonly string _dir;

    public AppConfigurationTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "rd-test-" + Guid.NewGuid().ToString("N"));
        AppConfiguration.DirectoryPath = _dir;
    }

    public void Dispose()
    {
        AppConfiguration.DirectoryPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RapidDraft", "Settings");
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void WriteThenRead_RoundTrips()
    {
        AppConfiguration.WriteJson("appearance.json", new AppearanceSettings { Outline = "#112233" });
        var read = AppConfiguration.ReadJson<AppearanceSettings>("appearance.json");
        Assert.Equal("#112233", read.Outline);
        // 默认值兜底
        Assert.Equal("#6F6F6F", read.Interface);
    }

    [Fact]
    public void Read_WhenMissing_ReturnsDefaults()
    {
        var read = AppConfiguration.ReadJson<AppearanceSettings>("appearance.json");
        Assert.Equal("#1E1E1E", read.Outline);
    }

    [Fact]
    public void Write_LeavesNoTemporaryFile()
    {
        AppConfiguration.WriteJson("appearance.json", new AppearanceSettings());
        var files = Directory.GetFiles(_dir);
        Assert.Single(files);
        Assert.EndsWith("appearance.json", files[0]);
    }
}
