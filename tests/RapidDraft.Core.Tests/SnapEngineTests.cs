using System.Drawing;
using RapidDraft.Core.Geometry;
using RapidDraft.Core.Rendering;
using Xunit;

namespace RapidDraft.Core.Tests;

public class SnapEngineTests
{
    private static RenderPolyline Line() => new() { Points = new() { new(0, 0), new(100, 0), new(100, 100) } };

    [Theory]
    [InlineData(1, 1, 0, 0, SnapKind.Endpoint)]
    [InlineData(51, 1, 50, 0, SnapKind.Midpoint)]
    [InlineData(25, 2, 25, 0, SnapKind.Nearest)]
    public void ResolvesVisibleGeometry(float x, float y, float sx, float sy, SnapKind kind)
    {
        var result = SnapEngine.Find(new[] { Line() }, new PointF(x, y), 8);
        Assert.True(result.HasValue);
        Assert.Equal(kind, result.Value.Kind);
        Assert.Equal(new PointF(sx, sy), result.Value.Point);
    }

    [Fact]
    public void OpenPathDoesNotSnapToImaginaryClosingEdge()
    {
        Assert.Null(SnapEngine.Find(new[] { Line() }, new PointF(30, 30), 5));
    }

    [Fact]
    public void HiddenLineDoesNotSnap()
    {
        var line = Line();
        line.HiddenLine = true;
        Assert.Null(SnapEngine.Find(new[] { line }, new PointF(0, 0), 5));
    }

    [Theory]
    [InlineData(255)]
    [InlineData(256)]
    [InlineData(257)]
    public void DenseSnapRetainsNearestIntersection(int count)
    {
        var lines = Enumerable.Range(0, count - 2).Select(i =>
            new RenderPolyline { Points = { new(-100, 2), new(80, 2) } }).ToList();
        lines.Add(new RenderPolyline { Points = { new(-100, 0), new(80, 0) } });
        lines.Add(new RenderPolyline { Points = { new(0, -100), new(0, 80) } });
        var index = new SnapIndex(lines);
        var candidates = index.Query(PointF.Empty, 3);
        Assert.Equal(count, candidates.Count);
        Assert.Equal(SnapKind.Intersection, SnapEngine.Find(candidates, PointF.Empty, 3)?.Kind);
    }

    [Fact]
    public void IndexIncludesArcCenterOutsideArcBounds()
    {
        var curve = new DrawingCurve(new(), 100, 100, 0, 0, Math.PI/4);
        var path = new RenderPolyline { Curve = curve, Points = curve.Sample() };
        var index = new SnapIndex(new[] { path });
        Assert.Same(path, Assert.Single(index.Query(PointF.Empty, 1)));
        Assert.Empty(index.Query(new PointF(300, 100), 1));
    }
}
