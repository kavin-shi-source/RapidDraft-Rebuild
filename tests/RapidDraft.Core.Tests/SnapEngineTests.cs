using System.Drawing;
using RapidDraft.Core.Geometry;
using RapidDraft.Core.Rendering;
using Xunit;

namespace RapidDraft.Core.Tests;

public class SnapEngineTests
{
    private static RenderPolyline Line() => new() { Points = new() { new(0, 0), new(100, 0), new(100, 100) } };

    [Theory]
    [InlineData(1, 1, 0, 0, SnapKind.Endpoint)]
    [InlineData(51, 1, 50, 0, SnapKind.Midpoint)]
    [InlineData(25, 2, 25, 0, SnapKind.Nearest)]
    public void ResolvesVisibleGeometry(float x, float y, float sx, float sy, SnapKind kind)
    {
        var result = SnapEngine.Find(new[] { Line() }, new PointF(x, y), 8);
        Assert.True(result.HasValue);
        Assert.Equal(kind, result.Value.Kind);
        Assert.Equal(new PointF(sx, sy), result.Value.Point);
    }

    [Fact]
    public void OpenPathDoesNotSnapToImaginaryClosingEdge()
    {
        Assert.Null(SnapEngine.Find(new[] { Line() }, new PointF(30, 30), 5));
    }

    [Fact]
    public void HiddenLineDoesNotSnap()
    {
        var line = Line();
        line.HiddenLine = true;
        Assert.Null(SnapEngine.Find(new[] { line }, new PointF(0, 0), 5));
    }
}
