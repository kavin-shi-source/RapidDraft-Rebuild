using System.Drawing;
using RapidDraft.Core.Annotation;
using Xunit;

namespace RapidDraft.Core.Tests;

public class LeaderItemTests
{
    [Fact]
    public void EffectivePoints_UsesPointsWhenMultiPoint()
    {
        var leader = new LeaderItem
        {
            Start = new PointF(0, 0),
            End = new PointF(100, 100),
            Points = new List<PointF> { new PointF(0, 0), new PointF(50, 20), new PointF(100, 100) }
        };
        var pts = leader.EffectivePoints;
        Assert.Equal(3, pts.Count);
        Assert.Equal(new PointF(50, 20), pts[1]);
    }

    [Fact]
    public void EffectivePoints_FallsBackToStartEnd()
    {
        var leader = new LeaderItem { Start = new PointF(0, 0), End = new PointF(10, 10) };
        var pts = leader.EffectivePoints;
        Assert.Equal(2, pts.Count);
        Assert.Equal(new PointF(0, 0), pts[0]);
        Assert.Equal(new PointF(10, 10), pts[1]);
    }

    [Fact]
    public void Translate_MovesPointsToo()
    {
        var leader = new LeaderItem
        {
            Start = new PointF(0, 0),
            End = new PointF(10, 10),
            Points = new List<PointF> { new PointF(0, 0), new PointF(5, 5), new PointF(10, 10) }
        };
        leader.Translate(100, 200);
        Assert.Equal(new PointF(105, 205), leader.Points![1]);
        Assert.Equal(new PointF(100, 200), leader.Start);
    }
}
