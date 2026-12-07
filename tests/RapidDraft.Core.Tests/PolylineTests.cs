using System.Drawing;
using RapidDraft.Core.Geometry;
using Xunit;

namespace RapidDraft.Core.Tests;

public class PolylineTests
{
    private static float[] Pt(float x, float y) => new float[] { x, y };

    [Fact]
    public void Normalize_DropsNaNAndShortPoints()
    {
        var input = new List<float[]>
        {
            Pt(0, 0),
            new float[] { float.NaN, 1 },
            new float[] { 5 },
            Pt(10, 0),
            Pt(float.PositiveInfinity, 3)
        };

        var result = Polyline.Normalize(input, closed: false);

        Assert.Equal(2, result.Count);
        Assert.Equal(new PointF(0, 0), result[0]);
        Assert.Equal(new PointF(10, 0), result[1]);
    }

    [Fact]
    public void Normalize_RemovesAdjacentDuplicates()
    {
        var input = new List<float[]> { Pt(0, 0), Pt(0, 0), Pt(10, 0), Pt(10.0000004f, 0), Pt(20, 0) };
        var result = Polyline.Normalize(input, closed: false);
        Assert.Equal(3, result.Count);
    }

    [Fact]
    public void Normalize_ClosedDedupsLastIfEqualsFirst()
    {
        var input = new List<float[]> { Pt(0, 0), Pt(10, 0), Pt(10, 10), Pt(0, 0) };
        var result = Polyline.Normalize(input, closed: true);
        Assert.Equal(3, result.Count);
        Assert.Equal(new PointF(0, 0), result[0]);
    }

    [Fact]
    public void Normalize_EmptyReturnsEmpty()
    {
        Assert.Empty(Polyline.Normalize(new List<float[]>(), closed: true));
    }
}
