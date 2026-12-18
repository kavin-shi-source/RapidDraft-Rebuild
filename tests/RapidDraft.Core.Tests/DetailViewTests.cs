using System.Drawing;
using RapidDraft.Core.Geometry;
using RapidDraft.Core.Rendering;
using Xunit;

namespace RapidDraft.Core.Tests;

public class DetailViewTests
{
    [Fact]
    public void Generate_CopiesAndScalesContentInsideCircle()
    {
        var source = new List<RenderPolyline>
        {
            new RenderPolyline { ObjectId = "a", Closed = true, Points = { new PointF(10, 10), new PointF(20, 10), new PointF(20, 20) } },
            new RenderPolyline { ObjectId = "b", Closed = false, Points = { new PointF(100, 100), new PointF(200, 200) } } // 圆外
        };
        var result = DetailView.Generate(source, new PointF(0, 0), 50f, 2f, new PointF(500, 500));

        var rp = Assert.Single(result); // 只有 a 在圆内
        Assert.Equal("a-detail", rp.ObjectId);
        // (10,10) → destination + (10-0)*2 = (520, 520)
        Assert.Equal(new PointF(520, 520), rp.Points[0]);
    }

    [Fact]
    public void Generate_SkipsOutsideContent()
    {
        var source = new List<RenderPolyline>
        {
            new RenderPolyline { ObjectId = "b", Closed = false, Points = { new PointF(100, 100), new PointF(200, 200) } }
        };
        Assert.Empty(DetailView.Generate(source, new PointF(0, 0), 50f, 2f, new PointF(0, 0)));
    }
    [Fact]
    public void CrossingSegmentIsClippedToDetailCircle()
    {
        var path=new RenderPolyline {ObjectId="cross",Points=new(){new(-100,0),new(100,0)}};
        var detail=Assert.Single(DetailView.Generate(new[]{path},new(0,0),50,2,new(500,500)));
        Assert.Equal(new PointF(400,500),detail.Points[0]);
        Assert.Equal(new PointF(600,500),detail.Points[^1]);
        Assert.False(detail.Closed);
    }

    [Fact]
    public void DetailCapturesEffectiveStrokeWithoutChangingSource()
    {
        var source = new RenderPolyline { Points = { new(-100,0), new(100,0) } };
        var result = DetailView.Generate(new[] { source }, new(), 50, 2, new(500,500), _ => true);
        Assert.True(Assert.Single(result).HiddenLine);
        Assert.False(source.HiddenLine);
    }
}
