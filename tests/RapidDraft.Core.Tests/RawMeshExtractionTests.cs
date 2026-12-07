using System.Drawing;
using RapidDraft.Core.Rendering;
using Xunit;

namespace RapidDraft.Core.Tests;

public class RawMeshExtractionTests
{
    private static RawMeshObject Quad(string id, float x0, float y0, float x1, float y1, float depth)
    {
        return new RawMeshObject
        {
            Id = id,
            Vertices = { new[] { x0, y0, depth }, new[] { x1, y0, depth }, new[] { x1, y1, depth }, new[] { x0, y1, depth } },
            Faces = { new[] { 0, 1, 2 }, new[] { 0, 2, 3 } }
        };
    }

    private static List<(PointF A, PointF B)> Segments(IEnumerable<RenderPolyline> paths)
    {
        var result = new List<(PointF, PointF)>();
        foreach (var p in paths)
        {
            int count = p.Closed ? p.Points.Count : p.Points.Count - 1;
            for (int i = 0; i < count; i++) result.Add((p.Points[i], p.Points[(i + 1) % p.Points.Count]));
        }
        return result;
    }

    [Fact]
    public void OpenPlaneIsClosedOutlineWithoutTriangulationDiagonal()
    {
        var result = SilhouetteExtractor.Extract(Quad("screen", 0, 0, 12000, 4000, 0), "顶视图");
        var p = Assert.Single(result);
        Assert.True(p.Closed);
        Assert.Equal(4, p.Points.Count);
        Assert.All(Segments(result), s => Assert.True(s.A.X == s.B.X || s.A.Y == s.B.Y));
    }

    [Fact]
    public void OpenTriangleBoundaryIsVisible()
    {
        var triangle = new RawMeshObject
        {
            Id = "triangle",
            Vertices = { new float[] { 0, 0, 0 }, new float[] { 100, 0, 0 }, new float[] { 0, 100, 0 } },
            Faces = { new[] { 0, 1, 2 } }
        };
        Assert.True(Assert.Single(SilhouetteExtractor.Extract(triangle, "顶视图")).Closed);
    }

    [Fact]
    public void CompletelyOccludedObjectIsNotDrawn()
    {
        var result = HiddenLineProjection.Project(new[] { Quad("back", 20, 20, 80, 80, 0), Quad("front", 0, 0, 100, 100, 20) }, "顶视图");
        Assert.Single(result);
        Assert.All(result, p => Assert.Equal("front", p.ObjectId));
    }

    [Fact]
    public void PartialOcclusionSplitsBackEdgesExactly()
    {
        var objects = new[] { Quad("back", 0, 0, 100, 100, 0), Quad("front", 40, -20, 60, 120, 10) };
        var result = HiddenLineProjection.Project(objects, "顶视图");
        var bottom = Segments(result.Where(p => p.ObjectId == "back"))
            .Where(s => Math.Abs(s.A.Y) < 0.001 && Math.Abs(s.B.Y) < 0.001)
            .Select(s => (Math.Min(s.A.X, s.B.X), Math.Max(s.A.X, s.B.X))).OrderBy(s => s.Item1).ToArray();
        Assert.Equal(2, bottom.Length);
        Assert.Equal(0f, bottom[0].Item1, 3);
        Assert.Equal(40f, bottom[0].Item2, 3);
        Assert.Equal(60f, bottom[1].Item1, 3);
        Assert.Equal(100f, bottom[1].Item2, 3);
        var withHidden = HiddenLineProjection.Project(objects, "顶视图", includeHidden: true);
        Assert.Contains(withHidden, p => p.ObjectId == "back" && p.HiddenLine);
    }

    [Fact]
    public void CreaseBetweenTwoVisibleFacesIsRetained()
    {
        var mesh = new RawMeshObject
        {
            Id = "fold",
            Vertices = { new float[] { 0, 0, 0 }, new float[] { 100, 0, 0 }, new float[] { 50, 50, 0 }, new float[] { 50, -50, 100 } },
            Faces = { new[] { 0, 1, 2 }, new[] { 0, 3, 1 } }
        };
        var edges = Segments(SilhouetteExtractor.Extract(mesh, "顶视图"));
        Assert.Contains(edges, e => e.A.Y == 0 && e.B.Y == 0 && Math.Abs(e.A.X - e.B.X) == 100);
    }

    [Fact]
    public void CoincidentProjectedEdgesAreNotDuplicated()
    {
        var result = HiddenLineProjection.Project(new[] { Quad("a", 0, 0, 100, 100, 0), Quad("b", 0, 0, 100, 100, 0) }, "顶视图");
        Assert.Equal(4, Segments(result).Count);
    }

    [Fact]
    public void DocumentPreservesClosedFlagsAndUnits()
    {
        var doc = SilhouetteExtractor.BuildDocument(new[] { Quad("screen", 0, 0, 12000, 4000, 0) });
        Assert.Equal("mm", doc.Unit);
        Assert.True(Assert.Single(doc.Polylines.Where(p => p.View == "顶视图")).Closed);
        Assert.DoesNotContain(doc.Polylines, p => p.HiddenLine);
    }
}
