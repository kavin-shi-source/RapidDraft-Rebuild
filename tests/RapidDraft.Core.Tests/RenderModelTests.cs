using System.Drawing;
using RapidDraft.Core.Document;
using RapidDraft.Core.Rendering;
using Xunit;

namespace RapidDraft.Core.Tests;

public class RenderModelTests
{
    private static ContourPolyline Poly(string id, string view, bool closed, bool hidden, params float[][] pts)
    {
        return new ContourPolyline
        {
            ObjectId = id,
            View = view,
            Closed = closed,
            HiddenLine = hidden,
            Points = new List<float[]>(pts)
        };
    }

    [Fact]
    public void From_CarriesPropertiesAndNormalizes()
    {
        var doc = new ContourDocument
        {
            Polylines =
            {
                Poly("a", "顶视图", closed: true, hidden: false,
                    new float[] { 0, 0 }, new float[] { 10, 0 }, new float[] { 10, 10 }, new float[] { 0, 0 })
            }
        };

        var model = RenderModel.From(doc);
        var rp = Assert.Single(model.Polylines);
        Assert.Equal("a", rp.ObjectId);
        Assert.Equal("顶视图", rp.View);
        Assert.True(rp.Closed);
        Assert.False(rp.HiddenLine);
        Assert.Equal(3, rp.Points.Count); // 闭合首尾去重
    }

    [Fact]
    public void From_ComputesBounds()
    {
        var doc = new ContourDocument
        {
            Polylines =
            {
                Poly("a", "顶视图", false, false, new float[] { 0, 0 }, new float[] { 100, 50 }),
                Poly("b", "顶视图", false, true, new float[] { -20, 5 }, new float[] { 30, -10 })
            }
        };

        var model = RenderModel.From(doc);
        // 视图排版把顶视图左上角对齐到 (0,0)
        Assert.Equal(new RectangleF(0, 0, 120, 60), model.Bounds);
    }

    [Fact]
    public void From_EmptyDocumentHasEmptyBounds()
    {
        var model = RenderModel.From(new ContourDocument());
        Assert.Empty(model.Polylines);
        Assert.True(model.Bounds.IsEmpty);
    }

    [Fact]
    public void From_SkipsDegeneratePolylines()
    {
        var doc = new ContourDocument
        {
            Polylines =
            {
                Poly("a", "顶视图", false, false, new float[] { 5, 5 }), // 单点 → 跳过
                Poly("b", "顶视图", false, false, new float[] { 0, 0 }, new float[] { 10, 10 })
            }
        };

        var model = RenderModel.From(doc);
        var rp = Assert.Single(model.Polylines);
        Assert.Equal("b", rp.ObjectId);
    }
}
