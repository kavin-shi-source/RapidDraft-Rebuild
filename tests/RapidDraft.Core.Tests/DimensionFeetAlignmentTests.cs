using System.Drawing;
using RapidDraft.Core.Dimension;
using Xunit;

namespace RapidDraft.Core.Tests;

public class DimensionFeetAlignmentTests
{
    [Fact]
    public void Align_HorizontalSetsFeetYKeepsValue()
    {
        var dim = new DimensionItem { Kind = "Aligned", First = new PointF(0, 10), Second = new PointF(100, 10) };
        var aligned = DimensionFeetAlignment.Align(dim, new PointF(50, 200));

        Assert.Equal(200f, aligned.First.Y);
        Assert.Equal(200f, aligned.Second.Y);
        Assert.Equal(0f, aligned.First.X);
        Assert.Equal(100f, aligned.Second.X);
        Assert.Equal(100f, DimensionGeometry.Compute(aligned, new DimensionStyle()).Value, 1);
    }

    [Fact]
    public void Align_VerticalSetsFeetX()
    {
        var dim = new DimensionItem { Kind = "Aligned", First = new PointF(10, 0), Second = new PointF(10, 200) };
        var aligned = DimensionFeetAlignment.Align(dim, new PointF(300, 50));

        Assert.Equal(300f, aligned.First.X);
        Assert.Equal(300f, aligned.Second.X);
        Assert.Equal(0f, aligned.First.Y);
        Assert.Equal(200f, aligned.Second.Y);
    }

    [Fact]
    public void CanAlign_OnlyLinearNonDegenerate()
    {
        Assert.True(DimensionFeetAlignment.CanAlign(new DimensionItem { Kind = "Aligned", First = new PointF(0, 0), Second = new PointF(100, 0) }));
        Assert.False(DimensionFeetAlignment.CanAlign(new DimensionItem { Kind = "Radius", First = new PointF(0, 0), Second = new PointF(100, 0) }));
        Assert.False(DimensionFeetAlignment.CanAlign(new DimensionItem { Kind = "Aligned", First = new PointF(0, 0), Second = new PointF(0, 0) }));
    }
}
