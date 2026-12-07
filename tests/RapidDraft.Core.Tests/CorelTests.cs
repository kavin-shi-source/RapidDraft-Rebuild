using RapidDraft.Core.Corel;
using Xunit;

namespace RapidDraft.Core.Tests;

public class CorelTests
{
    [Fact]
    public void ExtractExecutablePath_HandlesQuotedAndBare()
    {
        Assert.Equal(@"C:\Corel\CorelDRW.exe", CorelDrawDiscovery.ExtractExecutablePath("\"C:\\Corel\\CorelDRW.exe\" -Automation"));
        Assert.Equal(@"C:\Corel\CorelDRW.exe", CorelDrawDiscovery.ExtractExecutablePath("C:\\Corel\\CorelDRW.exe /a"));
        Assert.Equal("", CorelDrawDiscovery.ExtractExecutablePath("no-exe-here"));
        Assert.Equal("", CorelDrawDiscovery.ExtractExecutablePath(null));
    }

    [Fact]
    public void ForInstallation_MapsVersionAndLabel()
    {
        var inst = new CorelDrawInstallation("CorelDRAW.Application.24", 24, "CorelDRAW 2023", "24", "x");
        var fmt = CorelFileFormat.ForInstallation(inst);
        Assert.Equal(18, fmt.Version);
        Assert.Equal("X8", fmt.Label);

        var old = new CorelDrawInstallation("CorelDRAW.Application.15", 15, "CorelDRAW 15", "15", "x");
        Assert.Equal("X5", CorelFileFormat.ForInstallation(old).Label);

        var legacy = new CorelDrawInstallation("CorelDRAW.Application.12", 12, "CorelDRAW 12", "12", "x");
        Assert.Equal("12", CorelFileFormat.ForInstallation(legacy).Label);
    }
}
