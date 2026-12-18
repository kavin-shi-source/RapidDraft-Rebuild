using System.Drawing;
using RapidDraft.Core.Geometry;
using Xunit;

namespace RapidDraft.Core.Tests;

public class NumericInputTests
{
    private static bool Close(float a, float b) => Math.Abs(a - b) < 0.01f;

    [Fact]
    public void NonzeroOriginAndExtremeGrid()
    {
        Assert.True(NumericInput.TryParsePoint("200,50", new PointF(100, 50), out var point));
        Assert.Equal(new PointF(300, 100), point);
        var grid = GridPositions.Visible(12000, 12000.01, 0.0002).ToArray();
        Assert.InRange(grid.Length, 1, 51);
        Assert.Equal(grid.Distinct().Count(), grid.Length);
        Assert.Empty(GridPositions.Visible(0, 1e9, 0.0002));
        Assert.Empty(GridPositions.Visible(0, 1, double.NaN));
    }

    [Fact]
    public void Parse_Absolute()
    {
        Assert.True(NumericInput.TryParsePoint("100,200", new PointF(0, 0), out var p));
        Assert.True(Close(100, p.X) && Close(200, p.Y));
    }

    [Fact]
    public void Parse_Relative()
    {
        Assert.True(NumericInput.TryParsePoint("@10,-5", new PointF(50, 50), out var p));
        Assert.True(Close(60, p.X) && Close(45, p.Y));
    }

    [Fact]
    public void Parse_Polar()
    {
        Assert.True(NumericInput.TryParsePoint("100<45", new PointF(0, 0), out var p));
        Assert.True(Close(70.71f, p.X) && Close(70.71f, p.Y));

        Assert.True(NumericInput.TryParsePoint("100<90", new PointF(10, 10), out var p2));
        Assert.True(Close(10, p2.X) && Close(110, p2.Y));
    }

    [Fact]
    public void Parse_FullWidthNormalized()
    {
        Assert.True(NumericInput.TryParsePoint("100，200", new PointF(0, 0), out var p));
        Assert.True(Close(100, p.X) && Close(200, p.Y));

        Assert.True(NumericInput.TryParsePoint("100＜45", new PointF(0, 0), out var p2));
        Assert.True(Close(70.71f, p2.X));
    }

    [Fact]
    public void Parse_Invalid()
    {
        Assert.False(NumericInput.TryParsePoint("abc", new PointF(0, 0), out _));
        Assert.False(NumericInput.TryParsePoint("100", new PointF(0, 0), out _));      // 无逗号无角度
        Assert.False(NumericInput.TryParsePoint("-5<-10", new PointF(0, 0), out _));    // 负长度
        Assert.False(NumericInput.TryParsePoint(null, new PointF(0, 0), out _));
    }
}

public class AlignLayoutTests
{
    private static bool Close(float a, float b) => Math.Abs(a - b) < 0.01f;

    [Fact]
    public void AlignLeft_MovesToGroupMin()
    {
        var boxes = new List<RectangleF> { new RectangleF(0, 0, 10, 10), new RectangleF(20, 0, 10, 10) };
        var deltas = AlignLayout.Compute(boxes, AlignCommand.Left);
        Assert.True(Close(0, deltas[0].X));
        Assert.True(Close(-20, deltas[1].X));
    }

    [Fact]
    public void AlignCenterX_CentersToGroupCenter()
    {
        var boxes = new List<RectangleF> { new RectangleF(0, 0, 10, 10), new RectangleF(20, 0, 10, 10) };
        var deltas = AlignLayout.Compute(boxes, AlignCommand.CenterX);
        // minX=0 maxX=30 centerX=15；box0 中心 5 → +10；box1 中心 25 → -10
        Assert.True(Close(10, deltas[0].X));
        Assert.True(Close(-10, deltas[1].X));
    }

    [Fact]
    public void AlignTop_MovesToGroupMaxY()
    {
        var boxes = new List<RectangleF> { new RectangleF(0, 0, 10, 10), new RectangleF(0, 30, 10, 20) };
        // box1 Bottom=50=maxY；box0 Bottom=10 → +40
        var deltas = AlignLayout.Compute(boxes, AlignCommand.Top);
        Assert.True(Close(40, deltas[0].Y));
        Assert.True(Close(0, deltas[1].Y));
    }

    [Fact]
    public void DistributeX_SpacesEvenly()
    {
        var boxes = new List<RectangleF>
        {
            new RectangleF(0, 0, 10, 10),
            new RectangleF(10, 0, 10, 10),
            new RectangleF(50, 0, 10, 10)
        };
        var deltas = AlignLayout.Compute(boxes, AlignCommand.DistributeX);
        // minX=0 maxX=60 totalWidth=30 gap=15 → 中间 box1 移到 x=25
        Assert.True(Close(0, deltas[0].X));
        Assert.True(Close(15, deltas[1].X));
        Assert.True(Close(0, deltas[2].X));
    }
}
