using System.Drawing;
using System.Text.Json;
using RapidDraft.Core.Annotation;
using RapidDraft.Core.Dimension;
using RapidDraft.Core.Document;
using RapidDraft.Core.Export;
using RapidDraft.Core.Hatch;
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
        Assert.Contains("100\nAcDbPolyline\n", dxf);
        Assert.Contains("100\nAcDbEntity\n", dxf);
        Assert.Contains("9\n$INSUNITS\n70\n4\n", dxf);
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

    [Fact]
    public void Dimensions_AreExportedToSvgAndDxf()
    {
        var doc = JsonSerializer.Deserialize<ContourDocument>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "sample-scene.json")))!;
        var dim = new DimensionItem { First = new PointF(0, 0), Second = new PointF(3000, 0), LinePosition = new PointF(0, 500) };
        var scene = new CanvasScene();
        scene.Dimensions.Add(dim);
        var withDim = ExportSceneDto.From(RenderModel.From(doc), scene);

        string svg = SvgRenderer.Render(withDim);
        Assert.Contains("<text", svg);
        Assert.Contains("3000 mm", svg);

        string dxf = DxfRenderer.Render(withDim);
        Assert.Contains("TEXT", dxf);
        Assert.Contains("SOLID", dxf);
        Assert.Contains("3000 mm", dxf);
    }

    [Fact]
    public void TextAndLeader_AreExported()
    {
        var doc = JsonSerializer.Deserialize<ContourDocument>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "sample-scene.json")))!;
        var scene = new CanvasScene();
        scene.Texts.Add(new TextItem { Position = new PointF(100, 100), Value = "前台", Size = 140 });
        scene.Leaders.Add(new LeaderItem { Start = new PointF(0, 0), End = new PointF(300, 300), Text = "工艺说明", TextSize = 140 });
        var dto = ExportSceneDto.From(RenderModel.From(doc), scene);

        string svg = SvgRenderer.Render(dto);
        Assert.Contains("前台", svg);
        Assert.Contains("工艺说明", svg);

        string dxf = DxfRenderer.Render(dto);
        Assert.Contains("前台", dxf);
        Assert.Contains("工艺说明", dxf);
    }

    [Fact]
    public void Hatch_IsExportedAsLines()
    {
        var doc = JsonSerializer.Deserialize<ContourDocument>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "sample-scene.json")))!;
        var scene = new CanvasScene();
        scene.Hatches.Add(new HatchItem
        {
            Region = new List<PointF> { new PointF(0, 0), new PointF(100, 0), new PointF(100, 100), new PointF(0, 100) },
            Pattern = PatHatchPatterns.Cross(10f),
            Scale = 1f
        });
        var dto = ExportSceneDto.From(RenderModel.From(doc), scene);

        string dxf = DxfRenderer.Render(dto);
        Assert.Contains("\nLINE\n", dxf);

        string svg = SvgRenderer.Render(dto);
        Assert.Contains("<line", svg);
    }

    [Fact]
    public void Frame_IsExported()
    {
        var doc = JsonSerializer.Deserialize<ContourDocument>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "sample-scene.json")))!;
        var scene = new CanvasScene();
        scene.Frames.Add(new FrameItem { Bounds = new RectangleF(0, 0, 4000, 3000), Title = "展台方案" });
        var dto = ExportSceneDto.From(RenderModel.From(doc), scene);

        string svg = SvgRenderer.Render(dto);
        Assert.Contains("<rect", svg);
        Assert.Contains("展台方案", svg);

        string dxf = DxfRenderer.Render(dto);
        Assert.Contains("展台方案", dxf);
        Assert.Contains("LWPOLYLINE", dxf);
    }

    [Fact]
    public void FrameGeometry_TitleBlockInBottomRight()
    {
        var frame = new RectangleF(0, 0, 4000, 3000);
        var tb = FrameGeometry.TitleBlock(frame);
        Assert.Equal(400f, tb.Width, 1);
        Assert.Equal(120f, tb.Height, 1);
        Assert.Equal(4000f, tb.Right, 1);
        Assert.Equal(3000f, tb.Bottom, 1);
    }

    [Fact]
    public void LayerAssignment_AffectsExport()
    {
        var doc = new ContourDocument
        {
            Polylines =
            {
                new ContourPolyline
                {
                    ObjectId = "obj-1",
                    View = "顶视图",
                    Closed = true,
                    Points = { new float[] { 0, 0 }, new float[] { 100, 0 }, new float[] { 100, 100 }, new float[] { 0, 100 } }
                }
            }
        };
        var scene = new CanvasScene();
        scene.LayerAssignments["obj-1"] = "thick";
        var dto = ExportSceneDto.From(RenderModel.From(doc), scene, layers: LayerLibrary.Defaults());

        var p = Assert.Single(dto.Polylines);
        Assert.Equal("粗线", p.CadLayer);
        Assert.Equal(0.5f, p.Width, 3);
        string dxf = DxfRenderer.Render(dto);
        Assert.Contains("8\n粗线\n", dxf);
        Assert.Contains("2\n粗线\n", dxf);
    }
}
