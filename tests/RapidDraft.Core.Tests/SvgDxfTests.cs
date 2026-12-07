using System.Text.Json;
using RapidDraft.Core.Document;
using RapidDraft.Core.Export;
using RapidDraft.Core.Rendering;
using Xunit;

namespace RapidDraft.Core.Tests;

public class SvgDxfTests
{
    private static ExportSceneDto LoadDto()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "fixtures", "sample-scene.json");
        var doc = JsonSerializer.Deserialize<ContourDocument>(File.ReadAllText(path))!;
        return ExportSceneDto.From(RenderModel.From(doc));
    }

    [Fact]
    public void Svg_ContainsExpectedElements()
    {
        string svg = SvgRenderer.Render(LoadDto());
        Assert.Contains("<svg", svg);
        Assert.Contains("Z", svg);                       // 闭合轮廓
        Assert.Contains("stroke-dasharray", svg);        // 隐藏线虚线
        Assert.DoesNotContain("NaN", svg);
    }

    [Fact]
    public void Dxf_ContainsExpectedEntities()
    {
        string dxf = DxfRenderer.Render(LoadDto());
        Assert.Contains("LWPOLYLINE", dxf);
        Assert.Contains("8\n0", dxf);      // 图层 0
        Assert.Contains("70\n1", dxf);     // 闭合标志位
        Assert.DoesNotContain("NaN", dxf);
        Assert.EndsWith("0\nEOF\n", dxf);
    }

    [Fact]
    public void ExportService_WritesSvgFile()
    {
        var dto = LoadDto();
        string tmp = Path.Combine(Path.GetTempPath(), "rd-" + Guid.NewGuid().ToString("N") + ".svg");
        try
        {
            ExportService.Export(dto, "svg", tmp);
            Assert.Contains("<svg", File.ReadAllText(tmp));
        }
        finally
        {
            if (File.Exists(tmp)) File.Delete(tmp);
        }
    }
}
