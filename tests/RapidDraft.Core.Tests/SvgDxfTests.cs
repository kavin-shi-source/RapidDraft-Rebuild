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

    [Fact]
    public void SvgPaintsSolidBelowAnnotationsAndStylesDetailsAndFrameLines()
    {
        var dto = new ExportSceneDto();
        dto.Hatches.Add(new HatchItem
        {
            Pattern = new PatPattern { Name = "Solid" },
            Region = { new(0, 0), new(100, 0), new(100, 100), new(0, 100) }
        });
        dto.Texts.Add(new TextItem { Position = new(25, 25), Value = "visible", Size = 4 });
        dto.Frames.Add(new FrameItem { Structured = true, Bounds = new(0, 0, 200, 200) });
        dto.DetailViews.Add(new DetailViewItem
        {
            Radius = 10, Destination = new(120, 120),
            Content = { new RenderPolyline { HiddenLine = true, Points = { new(115, 120), new(125, 120) } } }
        });
        string svg = SvgRenderer.Render(dto);
        var xml = System.Xml.Linq.XDocument.Parse(svg);
        var detail = Assert.Single(xml.Descendants().Where(x => x.Attribute("stroke-dasharray") != null));
        Assert.Equal("none", detail.Attribute("fill")?.Value);
        Assert.Equal("#000000", detail.Attribute("stroke")?.Value);
        Assert.Equal(4, xml.Descendants().Count(x => x.Name.LocalName == "line" &&
            x.Parent?.Attribute("stroke")?.Value == "#000000"));
        Assert.Contains("visible", svg);
        Assert.Contains("evenodd", svg);
        Assert.True(svg.IndexOf("evenodd", StringComparison.Ordinal) < svg.IndexOf("visible", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(1,0)]
    [InlineData(-1,0)]
    [InlineData(0,1)]
    [InlineData(0,-1)]
    public void LeaderBaseFollowsFirstNonzeroSegment(int x, int y)
    {
        var leader = new LeaderItem { Points = new() { new(), new(), new(1000*x,1000*y), new(500,500) } };
        var arrow = LeaderGeometry.Arrow(leader);
        Assert.Equal(98f*x, (arrow[1].X + arrow[2].X)/2, 3);
        Assert.Equal(98f*y, (arrow[1].Y + arrow[2].Y)/2, 3);
        var bounds = new ExportSceneDto { Leaders = { leader } }.BoundsIncludingDimensions();
        Assert.All(arrow, p => { Assert.InRange(p.X, bounds.Left, bounds.Right); Assert.InRange(p.Y, bounds.Top, bounds.Bottom); });
    }

    [Fact]
    public void AnalyticalBoundsSurviveRotatedSampling()
    {
        var circle = new RapidDraft.Core.Geometry.DrawingCurve(new(), 150, 150, Math.PI/90, 0, Math.Tau);
        var path = new RenderPolyline { Curve = circle, Points = circle.Sample() };
        var scene = new CanvasScene { DrawnPaths = { path } };
        Assert.Equal(300f, new RenderModel().WithEdits(scene).Bounds.Width);
        var ellipse = circle with { RadiusY = 50, Rotation = Math.PI/2 };
        Assert.Equal(50f, ellipse.Extrema().Max(p => p.X), 3);
        var arc = circle with { Rotation = 0, Start = Math.PI/4, Sweep = -Math.PI/2 };
        Assert.True(arc.Extrema().Min(p => p.X) > 100);
        Assert.Equal(150f, arc.Extrema().Max(p => p.X), 3);
    }

    [Fact]
    public void RealExportKeepsLineVisibleAcrossSolidAndHole()
    {
        var dto = new ExportSceneDto { Bounds = new(0, 0, 100, 100) };
        dto.Hatches.Add(new HatchItem
        {
            Pattern = PatHatchPatterns.Solid(),
            Region = { new(0, 0), new(100, 0), new(100, 100), new(0, 100) },
            Holes = { new() { new(40, 40), new(60, 40), new(60, 60), new(40, 60) } }
        });
        dto.Polylines.Add(new ExportPolylineDto { Width = 2, Points = { new(5, 50), new(95, 50) } });
        dto.Texts.Add(new TextItem { Position = new(50, 75), Value = "TEST", Size = 10 });
        string svg = SvgRenderer.Render(dto);
        using var pdf = new MemoryStream();
        PdfRenderer.Render(dto, pdf, new PdfExportOptions(Paper: "A4", Orientation: "Portrait", ScaleDenominator: 1));
        Assert.Contains("evenodd", svg);
        Assert.True(pdf.Length > 100);
        string? directory = Environment.GetEnvironmentVariable("RAPIDDRAFT_DXF_TEST_ARTIFACTS");
        if (string.IsNullOrWhiteSpace(directory)) return;
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "paint.svg"), svg);
        File.WriteAllBytes(Path.Combine(directory, "paint.pdf"), pdf.ToArray());
    }

    [Fact]
    public void DxfDetailPreservesHiddenLine()
    {
        var dto = new ExportSceneDto();
        dto.DetailViews.Add(new DetailViewItem { Radius = 10,
            Content = { new RenderPolyline { HiddenLine = true, Points = { new(-5, 0), new(5, 0) } } } });
        var drawing = ReadDxf(dto);
        Assert.Contains(drawing.Entities.Polylines2D, path =>
            string.Equals("Dashed", path.Linetype.Name, StringComparison.OrdinalIgnoreCase));
    }
}
