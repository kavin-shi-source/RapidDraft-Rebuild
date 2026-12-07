using System.Drawing;
using RapidDraft.Core.Dimension;
using RapidDraft.Core.Geometry;
using Xunit;

namespace RapidDraft.Core.Tests;

public class RadialDimensionTests
{
    private static readonly DimensionStyle Style = new DimensionStyle { ShowUnit = true };

    private static bool Close(float a, float b) => Math.Abs(a - b) < 0.5f;

    [Fact]
    public void Circle3_TryFit_ComputesCenterAndRadius()
    {
        Assert.True(Circle3.TryFit(new PointF(100, 0), new PointF(0, 100), new PointF(-100, 0), out var center, out var radius));
        Assert.True(Close(0, center.X) && Close(0, center.Y));
        Assert.True(Close(100, radius));
    }

    [Fact]
    public void AngleMath_Between_RightAngle()
    {
        Assert.True(Close(MathF.PI / 2f, AngleMath.Between(new PointF(0, 0), new PointF(100, 0), new PointF(0, 100))));
    }

    [Fact]
    public void Radius_ComputesLeaderAndText()
    {
        var item = new DimensionItem { Kind = "Radius", First = new PointF(0, 0), Second = new PointF(100, 0) };
        var g = DimensionGeometry.Compute(item, Style);

        Assert.True(Close(100, g.Value));
        Assert.Equal("R100 mm", g.Text);
        Assert.Equal(3, g.Lines.Count); // 半径线 + 圆心十字(2)
        Assert.Single(g.Arrows);
        Assert.Single(g.Texts);
    }

    [Fact]
    public void Diameter_ComputesTwoArrowsAndDiameterText()
    {
        var item = new DimensionItem { Kind = "Diameter", First = new PointF(0, 0), Second = new PointF(50, 0) };
        var g = DimensionGeometry.Compute(item, Style);

        Assert.True(Close(100, g.Value));
        Assert.StartsWith("⌀", g.Text);
        Assert.Equal(3, g.Lines.Count); // 直径线 + 圆心十字(2)
        Assert.Equal(2, g.Arrows.Count);
    }

    [Fact]
    public void Angle_ComputesRaysArcAndDegrees()
    {
        var item = new DimensionItem { Kind = "Angle", First = new PointF(0, 0), Second = new PointF(100, 0), Third = new PointF(0, 100) };
        var g = DimensionGeometry.Compute(item, Style);

        Assert.True(Close(90, g.Value));
        Assert.Equal("90°", g.Text);
        Assert.Equal(2, g.Lines.Count);
        Assert.Single(g.Arcs);
        Assert.Single(g.Texts);
    }

    [Fact]
    public void ArcLength_ComputesHalfCircle()
    {
        // 三点 (100,0) (0,100) (-100,0) 构成半径 100 的半圆
        var item = new DimensionItem
        {
            Kind = "ArcLength",
            First = new PointF(100, 0),
            Second = new PointF(0, 100),
            Third = new PointF(-100, 0)
        };
        var g = DimensionGeometry.Compute(item, Style);

        Assert.True(Close(100f * MathF.PI, g.Value));
        Assert.StartsWith("⌒", g.Text);
        Assert.Equal(2, g.Lines.Count);
        Assert.Single(g.Arcs);
    }
}
