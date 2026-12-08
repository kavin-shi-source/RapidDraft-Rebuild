using System.Drawing;
using RapidDraft.Core.Dimension;
using RapidDraft.Core.Geometry;
using RapidDraft.Core.Rendering;
using Xunit;

namespace RapidDraft.Core.Tests;

public class AdvancedDimensionTests
{
    [Theory]
    [InlineData("Horizontal", 4000)]
    [InlineData("Vertical", 3000)]
    [InlineData("Aligned", 5000)]
    public void LinearKindsMeasureDifferentComponents(string kind, float expected)
    {
        var item = new DimensionItem { Kind = kind, First = new(100, 200), Second = new(4100, 3200), LinePosition = new(5000, 4000) };
        var g = DimensionGeometry.Compute(item, new DimensionStyle());
        Assert.Equal(expected, g.Value, 2);
        if (kind == "Horizontal") { Assert.Equal(4000f, g.Start.Y, 2); Assert.Equal(g.Start.Y, g.End.Y, 2); }
        if (kind == "Vertical") { Assert.Equal(5000f, g.Start.X, 2); Assert.Equal(g.Start.X, g.End.X, 2); }
    }

    [Fact]
    public void ObliqueAlignedFeetCannotChangeMeasuredLength()
    {
        var item = new DimensionItem { First = new(0, 0), Second = new(4000, 3000) };
        Assert.False(DimensionFeetAlignment.CanAlign(item));
        var result = DimensionFeetAlignment.Align(item, new(500, 500));
        Assert.Equal(item.First, result.First);
        Assert.Equal(item.Second, result.Second);
    }

    [Fact]
    public void AnglePlacementControlsRadius()
    {
        var item = new DimensionItem { Kind = "Angle", First = new(0, 0), Second = new(1000, 0), Third = new(0, 1000), AngularPlacement = new(300, 400) };
        var g = DimensionGeometry.Compute(item, new DimensionStyle());
        Assert.Equal(90f, g.Value, 2);
        Assert.Equal(500f, Circle3.Distance(item.First, g.Arcs[0][0]), 2);
        Assert.Equal(2, g.Arrows.Count);
    }

    [Fact]
    public void ClockwiseArcPassesThroughLowerHalfAndEndsCorrectly()
    {
        var item = new DimensionItem { Kind = "ArcLength", First = new(100, 0), Second = new(0, -100), Third = new(-100, 0) };
        var g = DimensionGeometry.Compute(item, new DimensionStyle());
        Assert.Equal(100f * MathF.PI, g.Value, 2);
        Assert.Equal(-100f, g.Arcs[0][24].Y, 2);
        Assert.Equal(-100f, g.Arcs[0][^1].X, 2);
        Assert.Equal(0f, g.Arcs[0][^1].Y, 2);
    }

    [Fact]
    public void IntersectionAndPerpendicularSnap()
    {
        var a = new RenderPolyline { Points = new() { new(0, 0), new(100, 0) } };
        var b = new RenderPolyline { Points = new() { new(30, -30), new(30, 70) } };
        var cross = SnapEngine.Find(new[] { a, b }, new(31, 1), 5);
        Assert.Equal(SnapKind.Intersection, cross!.Value.Kind);
        Assert.Equal(new PointF(30, 0), cross.Value.Point);
        var foot = SnapEngine.Find(new[] { a }, new(31, 1), 5, new PointF(30, 80));
        Assert.Equal(SnapKind.Perpendicular, foot!.Value.Kind);
        Assert.Equal(30f, foot.Value.Point.X, 4);
        Assert.Equal(0f, foot.Value.Point.Y, 4);
    }

    [Theory]
    [InlineData("NaN,0")]
    [InlineData("Infinity,0")]
    [InlineData("100<NaN")]
    public void NumericInputRejectsNonFinite(string text) =>
        Assert.False(NumericInput.TryParsePoint(text, new PointF(0, 0), out _));
}
