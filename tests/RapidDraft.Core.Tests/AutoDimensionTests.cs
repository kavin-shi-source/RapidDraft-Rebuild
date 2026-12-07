using System.Drawing;
using RapidDraft.Core.Dimension;
using Xunit;

namespace RapidDraft.Core.Tests;

public class AutoDimensionTests
{
    [Fact]
    public void Generates_HorizontalVerticalAndOverall()
    {
        var boxes = new List<RectangleF>
        {
            new RectangleF(0, 0, 100, 50),
            new RectangleF(150, 0, 100, 80)
        };
        var dims = AutoDimension.Generate(boxes, new AutoDimensionOptions());

        // 水平：2 每对象 + 1 整体；垂直：2 + 1 → 共 6
        Assert.Equal(6, dims.Count);

        // 整体水平（第 3 条，索引 2）= maxX - minX = 250
        var overallH = DimensionGeometry.Compute(dims[2], new DimensionStyle());
        Assert.Equal(250f, overallH.Value, 1);

        // 整体垂直（最后一条，索引 5）= maxY - minY = 80
        var overallV = DimensionGeometry.Compute(dims[5], new DimensionStyle());
        Assert.Equal(80f, overallV.Value, 1);

        // 每对象水平（索引 0）= 100
        var firstH = DimensionGeometry.Compute(dims[0], new DimensionStyle());
        Assert.Equal(100f, firstH.Value, 1);
    }

    [Fact]
    public void Generates_OnlyHorizontalWhenVerticalOff()
    {
        var boxes = new List<RectangleF> { new RectangleF(0, 0, 50, 50) };
        var dims = AutoDimension.Generate(boxes, new AutoDimensionOptions { Vertical = false });
        Assert.Equal(2, dims.Count); // 每对象 + 整体，仅水平
    }

    [Fact]
    public void Empty_ReturnsEmpty()
    {
        Assert.Empty(AutoDimension.Generate(new List<RectangleF>(), new AutoDimensionOptions()));
    }
    [Fact]
    public void FilterIsInclusiveAndOverallIsIndependent()
    {
        var boxes = new[] { new RectangleF(0, 0, 100, 200), new RectangleF(300, 0, 500, 600), new RectangleF(1000, 0, 700, 800) };
        var dims = AutoDimension.Generate(boxes, new AutoDimensionOptions { MinimumSize = 500, MaximumSize = 700, IncludeOverall = true });
        var values = dims.Select(d => DimensionGeometry.Compute(d, new DimensionStyle()).Value).ToArray();
        Assert.Equal(new[] { 500f, 700f, 1700f, 600f, 800f }, values);
    }

    [Fact]
    public void OverallOnlyAndCompactDuplicateIntervals()
    {
        var boxes = new[] { new RectangleF(0, 0, 1000, 500), new RectangleF(0, 600, 1000, 500) };
        var options = new AutoDimensionOptions { Compact = true, IncludeIndividual = false, MinimumSize = 9999 };
        Assert.Equal(2, AutoDimension.Generate(boxes, options).Count);
        options.IncludeIndividual = true;
        options.IncludeOverall = false;
        options.MinimumSize = 0;
        Assert.Single(AutoDimension.Generate(boxes, options).Where(d => d.Kind == "Horizontal"));
    }

    [Fact]
    public void CompactSeparatesOverlappingIntervals()
    {
        var boxes = new[] { new RectangleF(0, 0, 1000, 100), new RectangleF(500, 0, 1000, 100) };
        var dims = AutoDimension.Generate(boxes, new AutoDimensionOptions { Compact = true, IncludeOverall = false, Vertical = false });
        Assert.Equal(2, dims.Count);
        Assert.NotEqual(dims[0].LinePosition.Y, dims[1].LinePosition.Y);
    }
}
