using System.Drawing;
using RapidDraft.Core.Dimension;
using Xunit;

namespace RapidDraft.Core.Tests;

public class DimensionTests
{
    private static readonly DimensionStyle Style = new DimensionStyle
    {
        ArrowType = 0,
        ExtensionBeyond = 70f,
        OriginOffset = 70f,
        ShowUnit = true
    };

    private static bool Close(float a, float b) => Math.Abs(a - b) < 0.001f;

    [Fact]
    public void Horizontal_ComputesValueAndGeometry()
    {
        var item = new DimensionItem { First = new PointF(0, 0), Second = new PointF(100, 0), LinePosition = new PointF(0, 50) };
        var g = DimensionGeometry.Compute(item, Style);

        Assert.True(Close(100f, g.Value));
        Assert.Equal("100 mm", g.Text);
        Assert.True(Close(0, g.Start.X) && Close(50, g.Start.Y));
        Assert.True(Close(100, g.End.X) && Close(50, g.End.Y));
        Assert.True(Close(50, g.TextPosition.X) && Close(50 + item.TextSize * 0.8f + Style.ExtensionBeyond, g.TextPosition.Y));
        Assert.True(Close(0, g.TextRotation));          // 水平
    }

    [Fact]
    public void ShowUnitFalse_OmitsSuffix()
    {
        var style = new DimensionStyle { ShowUnit = false };
        var item = new DimensionItem { First = new PointF(0, 0), Second = new PointF(3000, 0), LinePosition = new PointF(0, 100) };
        Assert.Equal("3000", DimensionGeometry.Compute(item, style).Text);
    }

    [Fact]
    public void NegativeOffset_FlipsExtensionDirection()
    {
        var item = new DimensionItem { First = new PointF(0, 0), Second = new PointF(100, 0), LinePosition = new PointF(0, -50) };
        var g = DimensionGeometry.Compute(item, Style);

        Assert.True(Close(-50, g.Start.Y));
        // 延伸线从测量点向下（负方向）延伸
        Assert.True(Close(-70, g.Ext1Start.Y));
        Assert.True(Close(-120, g.Ext1End.Y));
    }

    [Fact]
    public void Vertical_ComputesLeftNormal()
    {
        var item = new DimensionItem { First = new PointF(0, 0), Second = new PointF(0, 200), LinePosition = new PointF(50, 0) };
        var g = DimensionGeometry.Compute(item, Style);

        Assert.True(Close(200, g.Value));
        Assert.True(Close(50, g.Start.X) && Close(0, g.Start.Y));
        Assert.True(Close(50, g.End.X) && Close(200, g.End.Y));
    }

    [Fact]
    public void UserText_OverridesMeasuredValue()
    {
        var item = new DimensionItem
        {
            First = new PointF(0, 0),
            Second = new PointF(100, 0),
            LinePosition = new PointF(0, 50),
            UserText = "定制"
        };
        Assert.Equal("定制", DimensionGeometry.Compute(item, Style).Text);
    }

    [Fact]
    public void FilledArrow_HasTipAsFirstVertex()
    {
        var poly = DimensionGeometry.FilledArrow(new PointF(0, 0), new PointF(1, 0), 10f);
        Assert.Equal(3, poly.Count);
        Assert.Equal(new PointF(0, 0), poly[0]);
    }
    [Theory]
    [InlineData("Horizontal", 60f)]
    [InlineData("Vertical", 140f)]
    [InlineData("Aligned", 300f)]
    public void TextCenterClearsDimensionLine(string kind, float size)
    {
        var item = new DimensionItem { Kind = kind, First = new(0, 0), Second = new(4000, 3000),
            LinePosition = new(6000, 5000), TextSize = size };
        var geometry = DimensionGeometry.Compute(item, Style);
        float distance = Math.Abs((geometry.TextPosition.X - geometry.Start.X) * geometry.Normal.X +
            (geometry.TextPosition.Y - geometry.Start.Y) * geometry.Normal.Y);
        Assert.True(distance >= size * 0.79f);
        Assert.Equal(size, geometry.TextSize);
    }
}
