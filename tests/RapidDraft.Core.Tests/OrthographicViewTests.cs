using System.Drawing;
using System.Numerics;
using RapidDraft.Core.Rendering;
using Xunit;

namespace RapidDraft.Core.Tests;

public class OrthographicViewTests
{
    [Theory]
    [InlineData("顶视图", 11, 23, 37)]
    [InlineData("底视图", 11, -23, -37)]
    [InlineData("前视图", 11, 37, -23)]
    [InlineData("后视图", -11, 37, 23)]
    [InlineData("左视图", -23, 37, -11)]
    [InlineData("右视图", 23, 37, 11)]
    public void WorldPointUsesExpectedScreenAxes(string view, int x, int y, int depth)
    {
        Assert.Equal(((double)x, (double)y, (double)depth), OrthographicViews.Project(view, 11, 23, 37));
    }

    [Theory]
    [InlineData("顶视图")]
    [InlineData("底视图")]
    [InlineData("前视图")]
    [InlineData("后视图")]
    [InlineData("左视图")]
    [InlineData("右视图")]
    public void ProjectionFrameIsRightHanded(string view)
    {
        var x = OrthographicViews.Project(view, 1, 0, 0);
        var y = OrthographicViews.Project(view, 0, 1, 0);
        var z = OrthographicViews.Project(view, 0, 0, 1);
        Vector3 right = new((float)x.X, (float)y.X, (float)z.X);
        Vector3 up = new((float)x.Y, (float)y.Y, (float)z.Y);
        Vector3 near = new((float)x.Depth, (float)y.Depth, (float)z.Depth);
        Assert.Equal(near, Vector3.Cross(right, up));
    }

    [Theory]
    [InlineData("左视图", true)]
    [InlineData("右视图", false)]
    public void SideViewsPreserveOppositeMarkerOrder(string view, bool positiveYOnLeft)
    {
        var a = SideTriangle("negativeY", -100, -80);
        var b = SideTriangle("positiveY", 50, 80);
        var result = HiddenLineProjection.Project(new[] { a, b }, view);
        float ax = Assert.Single(result.Where(p => p.ObjectId == a.Id)).Points.Min(p => p.X);
        float bx = Assert.Single(result.Where(p => p.ObjectId == b.Id)).Points.Min(p => p.X);
        Assert.Equal(positiveYOnLeft, bx < ax);
    }

    [Theory]
    [InlineData("前视图", "negativeY")]
    [InlineData("后视图", "positiveY")]
    public void OppositeViewsOccludeUsingCorrectNearSide(string view, string visible)
    {
        var a = FrontQuad("negativeY", -10);
        var b = FrontQuad("positiveY", 10);
        var result = HiddenLineProjection.Project(new[] { a, b }, view);
        Assert.Equal(visible, Assert.Single(result).ObjectId);
    }

    [Theory]
    [InlineData("左视图", "negativeX")]
    [InlineData("右视图", "positiveX")]
    public void SideViewsOccludeUsingCorrectNearSide(string view, string visible)
    {
        var a = SideQuad("negativeX", -10);
        var b = SideQuad("positiveX", 10);
        var result = HiddenLineProjection.Project(new[] { a, b }, view);
        Assert.Equal(visible, Assert.Single(result).ObjectId);
    }

    [Fact]
    public void RequestedViewIsTheOnlyGeneratedView()
    {
        var doc = SilhouetteExtractor.BuildDocument(new[] { SideTriangle("a", 0, 100) }, new[] { "右视图" });
        Assert.Equal("右视图", Assert.Single(doc.Polylines).View);
        Assert.Equal("mm", doc.Unit);
    }

    [Theory]
    [InlineData("#view_top", "顶视图")]
    [InlineData("view_left", "左视图")]
    [InlineData("#view_right", "右视图")]
    [InlineData("#view_bottom", "底视图")]
    [InlineData("#view_front", "前视图")]
    [InlineData("#view_back", "后视图")]
    [InlineData("#view_persp_user", null)]
    [InlineData("#view_iso_user", null)]
    [InlineData(null, null)]
    public void MapsMaxStandardViewport(string? input, string? expected) =>
        Assert.Equal(expected, OrthographicViews.FromMaxViewport(input));

    [Theory]
    [InlineData("", null)]
    [InlineData("RDVIEW #view_right\n", "右视图")]
    [InlineData("RDVIEW #view_top\n", "顶视图")]
    public void MeshReaderAcceptsLegacyAndCurrentViewportTrailer(string trailer, string? expected)
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "1\nobj-1\n3 1\n0 0 0\n0 100 0\n0 0 50\n1 2 3\n1 0 0\n" + trailer);
            var mesh = Assert.Single(RawMeshReader.Read(path, out var view));
            Assert.Equal(expected, view);
            Assert.Equal(3, mesh.Vertices.Count);
            Assert.Equal(new[] { 0, 1, 2 }, Assert.Single(mesh.Faces));
        }
        finally { File.Delete(path); }
    }

    private static RawMeshObject SideTriangle(string id, float minY, float maxY) => new()
    {
        Id = id,
        Vertices = { new float[] { 0, minY, 0 }, new float[] { 0, maxY, 0 }, new float[] { 0, minY, 40 } },
        Faces = { new[] { 0, 1, 2 } }
    };

    private static RawMeshObject FrontQuad(string id, float y) => new()
    {
        Id = id,
        Vertices = { new float[] { 0, y, 0 }, new float[] { 100, y, 0 }, new float[] { 100, y, 50 }, new float[] { 0, y, 50 } },
        Faces = { new[] { 0, 1, 2 }, new[] { 0, 2, 3 } }
    };

    private static RawMeshObject SideQuad(string id, float x) => new()
    {
        Id = id,
        Vertices = { new float[] { x, 0, 0 }, new float[] { x, 100, 0 }, new float[] { x, 100, 50 }, new float[] { x, 0, 50 } },
        Faces = { new[] { 0, 1, 2 }, new[] { 0, 2, 3 } }
    };

    [Theory]
    [InlineData("NaN 0 0\n1 2 3\n0 0 1")]
    [InlineData("1 2\n1 2 3\n0 0 1")]
    [InlineData("0 0 1\n1 2 4\n0 0 1")]
    [InlineData("0 0 1\n1 2 3")]
    [InlineData("0 0 1\n1 2 3\n0 0 1\nextra")]
    public void MeshRejectsDamagedSecondObject(string tail)
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "2\nempty\n0 0\nbroken\n3 1\n0 0 0\n0 1 0\n" + tail);
            var error = Assert.Throws<InvalidDataException>(() => RawMeshReader.Read(path));
            Assert.Contains("broken", error.Message);
            Assert.Contains("行", error.Message);
        }
        finally { File.Delete(path); }
    }
}
