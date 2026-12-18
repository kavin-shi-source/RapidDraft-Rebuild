using System.Drawing;
using RapidDraft.Core.Dimension;
using RapidDraft.Core.Geometry;
using RapidDraft.Core.Rendering;
using Xunit;

namespace RapidDraft.Core.Tests;

public class GeometryCheckTests
{
    private static RenderPolyline Poly(string id, bool closed, params PointF[] pts)
        => new RenderPolyline { ObjectId = id, Closed = closed, Points = new List<PointF>(pts) };

    [Fact]
    public void Inspect_DetectsNearClosedOpenPath()
    {
        var polys = new List<RenderPolyline>
        {
            Poly("a", false, new PointF(0, 0), new PointF(10, 0), new PointF(10, 10), new PointF(0.5f, 0.5f))
        };
        var issues = GeometryChecker.Inspect(polys, 1f);
        var issue = Assert.Single(issues);
        Assert.Equal("开放路径", issue.Category);
        Assert.True(issue.Repairable);
    }

    [Fact]
    public void Inspect_IgnoresClosedAndFarOpen()
    {
        var polys = new List<RenderPolyline>
        {
            Poly("a", true, new PointF(0, 0), new PointF(10, 0), new PointF(10, 10)),
            Poly("b", false, new PointF(0, 0), new PointF(100, 0)) // 首尾远
        };
        Assert.Empty(GeometryChecker.Inspect(polys, 1f));
    }

    [Fact]
    public void RepairRejectsCollinearAndCrossedRingsButAcceptsToleranceBoundary()
    {
        var line = Poly("line", false, new(0,0), new(100,0), new(200,0), new(0,0.5f));
        var bow = Poly("cross", false, new(0,0), new(80,100), new(0,100), new(100,0), new(0,0.5f));
        var triangle = Poly("valid", false, new(0,0), new(100,0), new(100,50), new(0,1));
        Assert.False(GeometryChecker.CanClose(line, 1));
        Assert.False(GeometryChecker.CanClose(bow, 1));
        Assert.True(GeometryChecker.CanClose(triangle, 1));
        line.Points.RemoveAt(3);
        line.Closed = true;
        Assert.False(Assert.Single(GeometryChecker.Inspect(new[] {line})).Repairable);
    }

    [Fact]
    public void Inspect_DetectsDegenerate()
    {
        var polys = new List<RenderPolyline> { Poly("a", false, new PointF(5, 5)) };
        var issue = Assert.Single(GeometryChecker.Inspect(polys));
        Assert.Equal("退化", issue.Category);
        Assert.False(issue.Repairable);
    }
}

public class ContinuousDimensionTests
{
    [Fact]
    public void Generate_ChainsConsecutivePairs()
    {
        var points = new List<PointF> { new PointF(0, 0), new PointF(100, 0), new PointF(250, 0) };
        var dims = ContinuousDimension.Generate(points, new PointF(0, 50));
        Assert.Equal(2, dims.Count);
        Assert.Equal(100f, DimensionGeometry.Compute(dims[0], new DimensionStyle()).Value, 1);
        Assert.Equal(150f, DimensionGeometry.Compute(dims[1], new DimensionStyle()).Value, 1);
    }
}
