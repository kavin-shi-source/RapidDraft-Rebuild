using System.Drawing;
using System.Text.Json;
using System.Text;
using netDxf;
using netDxf.Units;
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

    private static DxfDocument ReadDxf(ExportSceneDto dto)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(DxfRenderer.Render(dto)));
        var document = DxfDocument.Load(stream);
        Assert.NotNull(document);
        return document!;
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
        var dxf = ReadDxf(LoadDto());
        Assert.Equal(DrawingUnits.Millimeters, dxf.DrawingVariables.InsUnits);
        Assert.Contains(dxf.Entities.Polylines2D, p => p.IsClosed);
        Assert.Contains(dxf.Entities.Polylines2D, p => p.Layer.Name == "0");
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

        var dxf = ReadDxf(withDim);
        Assert.NotEmpty(dxf.Entities.Solids);
        Assert.Contains(dxf.Entities.Texts, t => t.Value == "3000 mm");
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

        var dxf = ReadDxf(dto);
        Assert.Contains(dxf.Entities.Texts, t => t.Value == "前台");
        Assert.Contains(dxf.Entities.Texts, t => t.Value == "工艺说明");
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

        var dxf = ReadDxf(dto);
        Assert.NotEmpty(dxf.Entities.Lines);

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

        var dxf = ReadDxf(dto);
        Assert.Contains(dxf.Entities.Texts, t => t.Value == "展台方案");
        Assert.NotEmpty(dxf.Entities.Polylines2D);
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
        var dxf = ReadDxf(dto);
        Assert.Equal("粗线", Assert.Single(dxf.Entities.Polylines2D).Layer.Name);
    }
}
