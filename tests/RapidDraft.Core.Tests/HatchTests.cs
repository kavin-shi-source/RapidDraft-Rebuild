using System.Drawing;
using RapidDraft.Core.Annotation;
using RapidDraft.Core.Dimension;
using RapidDraft.Core.Geometry;
using RapidDraft.Core.Hatch;
using Xunit;

namespace RapidDraft.Core.Tests;

public class HatchTests
{
    private static PointF P(float x, float y) => new PointF(x, y);

    private static readonly IReadOnlyList<PointF> Square = new List<PointF>
    {
        P(0, 0), P(100, 0), P(100, 100), P(0, 100)
    };

    [Fact]
    public void Parse_ReadsHeaderAndLineFamilies()
    {
        string text = "; 注释\n*CONCRETE, 混凝土\n45, 0, 0, 0, 10\n0, 0, 0, 0, 5, 4, -1\n";
        var patterns = PatHatchPatterns.Parse(text);

        var p = Assert.Single(patterns);
        Assert.Equal("CONCRETE", p.Name);
        Assert.Equal("混凝土", p.Description);
        Assert.Equal(2, p.Lines.Count);
        Assert.Equal(45f, p.Lines[0].Angle);
        Assert.Empty(p.Lines[0].Dashes);
        Assert.Equal(5f, p.Lines[1].DeltaY);
        Assert.Equal(new float[] { 4f, -1f }, p.Lines[1].Dashes);
    }

    [Fact]
    public void Parse_StripsDosEofAndSkipsMalformed()
    {
        string text = "*A, a\n0, 0, 0, 0, 10\u001a\n*B, b\nbad line\n90, 1, 1, 0, 20\n";
        var patterns = PatHatchPatterns.Parse(text);
        Assert.Equal(2, patterns.Count);
        Assert.Equal("A", patterns[0].Name);
        Assert.Single(patterns[0].Lines);
        Assert.Single(patterns[1].Lines);
        Assert.Equal(90f, patterns[1].Lines[0].Angle);
    }

    [Fact]
    public void BuiltIn_CrossHasTwoFamilies()
    {
        var cross = PatHatchPatterns.Cross(100f);
        Assert.Equal(2, cross.Lines.Count);
        Assert.Equal(0f, cross.Lines[0].Angle);
        Assert.Equal(90f, cross.Lines[1].Angle);
        Assert.Empty(PatHatchPatterns.Solid().Lines);
    }

    [Fact]
    public void RecommendedScale_IsTwentyOverMedianSpacing()
    {
        var p = PatHatchPatterns.Horizontal(10f);
        Assert.Equal(2f, PatHatchPatterns.RecommendedScale(p), 3);
    }

    [Fact]
    public void Generate_HorizontalLinesOnSquare()
    {
        var segments = HatchFill.Generate(PatHatchPatterns.Horizontal(10f), Square, 1f);
        Assert.NotEmpty(segments);
        Assert.InRange(segments.Count, 9, 11);
        foreach (var s in segments)
        {
            Assert.Equal(s.A.Y, s.B.Y, 3); // 水平
        }
    }

    [Fact]
    public void Generate_CrossHasBothDirections()
    {
        var segments = HatchFill.Generate(PatHatchPatterns.Cross(10f), Square, 1f);
        Assert.InRange(segments.Count, 18, 22);
        int horizontal = segments.Count(s => Math.Abs(s.A.Y - s.B.Y) < 0.01f);
        int vertical = segments.Count(s => Math.Abs(s.A.X - s.B.X) < 0.01f);
        Assert.InRange(horizontal, 9, 11);
        Assert.InRange(vertical, 9, 11);
    }

    [Fact]
    public void Generate_DashedSplitsIntoShortSegments()
    {
        var dashed = new PatPattern { Name = "Dash" };
        dashed.Lines.Add(new PatLineFamily { Angle = 0, DeltaY = 10, Dashes = { 5f, -5f } });
        var segments = HatchFill.Generate(dashed, Square, 1f);
        Assert.NotEmpty(segments);
        foreach (var s in segments)
        {
            float len = MathF.Abs(s.B.X - s.A.X);
            Assert.True(len <= 5.01f, $"线段过长: {len}");
        }
        // 虚线应比实线产生更多段
        var solid = HatchFill.Generate(PatHatchPatterns.Horizontal(10f), Square, 1f);
        Assert.True(segments.Count > solid.Count);
    }

    [Fact]
    public void Generate_TriangleClipsToShape()
    {
        var tri = new List<PointF> { P(0, 0), P(100, 0), P(50, 100) };
        var segments = HatchFill.Generate(PatHatchPatterns.Horizontal(20f), tri, 1f);
        Assert.NotEmpty(segments);
        foreach (var s in segments)
        {
            // 所有线段应在三角形包围盒内
            Assert.InRange(s.A.X, 0, 100);
            Assert.InRange(s.B.X, 0, 100);
            Assert.InRange(s.A.Y, 0, 100);
        }
    }

    [Fact]
    public void PolygonContains_InsideAndOutside()
    {
        var square = new List<PointF> { P(0, 0), P(10, 0), P(10, 10), P(0, 10) };
        Assert.True(Polygon.Contains(square, P(5, 5)));
        Assert.False(Polygon.Contains(square, P(15, 5)));
        Assert.False(Polygon.Contains(square, P(5, -5)));
    }

    [Fact]
    public void HatchItem_SegmentsUsesDefaultScaleWhenZero()
    {
        var hatch = new HatchItem
        {
            Region = new List<PointF>(Square),
            Pattern = PatHatchPatterns.Horizontal(10f),
            Scale = 0f
        };
        var segments = hatch.Segments(1f);
        Assert.NotEmpty(segments);
    }

    [Fact]
    public void CanvasScene_Clone_IsDeepCopy()
    {
        var scene = new CanvasScene();
        scene.Hatches.Add(new HatchItem
        {
            Id = "h1",
            Pattern = PatHatchPatterns.Cross(10f),
            Region = { new PointF(0, 0), new PointF(10, 0), new PointF(10, 10) }
        });
        scene.Dimensions.Add(new DimensionItem { Id = "d1", First = new PointF(0, 0), Second = new PointF(10, 0) });
        scene.LayerAssignments["a"] = "thin";

        var clone = scene.Clone();
        clone.Hatches[0].Pattern.Lines[0].Angle = 45f;
        clone.Dimensions[0].First = new PointF(99, 99);
        clone.LayerAssignments["a"] = "thick";

        Assert.Equal(0f, scene.Hatches[0].Pattern.Lines[0].Angle);
        Assert.Equal(0f, scene.Dimensions[0].First.X);
        Assert.Equal("thin", scene.LayerAssignments["a"]);
    }

    [Fact]
    public void Parse_RealPatFiles_AllSucceed()
    {
        string dir = Path.Combine(AppContext.BaseDirectory, "fixtures", "pat");
        Assert.True(Directory.Exists(dir));
        string[] files = Directory.GetFiles(dir)
            .Where(f => f.EndsWith(".PAT", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        Assert.NotEmpty(files);
        foreach (string file in files)
        {
            string text = PatHatchPatterns.ReadFile(file);
            var patterns = PatHatchPatterns.Parse(text);
            Assert.NotEmpty(patterns);
            Assert.All(patterns, p => Assert.True(p.Lines.Count > 0, $"{Path.GetFileName(file)} 的图案 {p.Name} 无线族"));
        }
    }
}
