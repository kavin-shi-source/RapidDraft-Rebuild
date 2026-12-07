using System.Text;
using RapidDraft.Core.Export;
using Xunit;

namespace RapidDraft.Core.Tests;

public class DwgTests
{
    [Fact]
    public void IsValidDwg_ChecksAc10Header()
    {
        string tmp = Path.Combine(Path.GetTempPath(), "rd-dwg-" + Guid.NewGuid().ToString("N") + ".dwg");
        try
        {
            File.WriteAllBytes(tmp, Encoding.ASCII.GetBytes("AC1027" + new string('x', 200)));
            Assert.True(AutoCadDwgConverter.IsValidDwg(tmp));

            File.WriteAllBytes(tmp, Encoding.ASCII.GetBytes("AC" + new string('x', 200)));
            Assert.False(AutoCadDwgConverter.IsValidDwg(tmp));

            File.WriteAllBytes(tmp, Encoding.ASCII.GetBytes("AC1027")); // < 100 字节
            Assert.False(AutoCadDwgConverter.IsValidDwg(tmp));
        }
        finally
        {
            if (File.Exists(tmp)) File.Delete(tmp);
        }
    }

    [Fact]
    public void BuildSaveScript_ContainsSaveAs2018()
    {
        string script = AutoCadDwgConverter.BuildSaveScript(@"C:\out\drawing.dwg");
        Assert.Contains("SAVEAS", script);
        Assert.Contains("2018", script);
        Assert.Contains("C:/out/drawing.dwg", script);
        Assert.Contains("_.QUIT", script);
    }
}
