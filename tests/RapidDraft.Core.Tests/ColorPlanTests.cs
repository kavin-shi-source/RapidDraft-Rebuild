using System.Drawing;
using RapidDraft.Core.Document;
using RapidDraft.Core.Rendering;
using Xunit;

namespace RapidDraft.Core.Tests;

public class ColorPlanTests
{
    [Fact]
    public void Build_ProjectsAndBuildsTriangles()
    {
        var asset = new ColorPlanAsset
        {
            Color = new float[] { 255, 0, 0, 255 },
            Vertices = { new float[] { 0, 0, 0 }, new float[] { 100, 0, 0 }, new float[] { 100, 100, 0 } },
            Triangles = { new float[] { 0, 1, 2 } }
        };
        var tris = ColorPlan2D.Build(asset, "顶视图");
        var t = Assert.Single(tris);
        Assert.Equal(new PointF(0, 0), t.P1);
        Assert.Equal(new PointF(100, 0), t.P2);
        Assert.Equal((byte)255, t.R);
        Assert.Equal((byte)0, t.G);
        Assert.Equal((byte)255, t.A);
    }

    [Fact]
    public void Build_ProjectionPerView()
    {
        var asset = new ColorPlanAsset
        {
            Vertices = { new float[] { 1, 2, 3 }, new float[] { 4, 5, 6 }, new float[] { 7, 8, 9 } },
            Triangles = { new float[] { 0, 1, 2 } }
        };
        var front = ColorPlan2D.Build(asset, "前视图");
        Assert.Equal(new PointF(1, 3), front[0].P1); // (x, z)

        var left = ColorPlan2D.Build(asset, "左视图");
        Assert.Equal(new PointF(-2, 3), left[0].P1);
        Assert.Equal(new PointF(2, 3), ColorPlan2D.Build(asset, "右视图")[0].P1);
        Assert.Equal(new PointF(-1, 3), ColorPlan2D.Build(asset, "后视图")[0].P1);
        Assert.Equal(new PointF(1, -2), ColorPlan2D.Build(asset, "底视图")[0].P1);
    }
}
