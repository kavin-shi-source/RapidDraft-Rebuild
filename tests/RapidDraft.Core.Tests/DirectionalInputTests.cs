using System.Drawing;
using RapidDraft.Core.Geometry;
using Xunit;

namespace RapidDraft.Core.Tests;

public class DirectionalInputTests
{
    [Fact]
    public void LengthUsesPointerDirection()
    {
        Assert.True(NumericInput.TryParseDistance("5000", new PointF(10,20), new PointF(14,23), out var point));
        Assert.Equal(new PointF(4010,3020), point);
    }

    [Theory]
    [InlineData("NaN")]
    [InlineData("-10")]
    [InlineData("0")]
    [InlineData("10,20")]
    public void RejectsInvalidDistance(string value) =>
        Assert.False(NumericInput.TryParseDistance(value, PointF.Empty, new PointF(1,0), out _));

    [Fact]
    public void RequiresDirectionAndOrigin()
    {
        Assert.False(NumericInput.TryParseDistance("100", PointF.Empty, PointF.Empty, out _));
        Assert.False(NumericInput.TryParseDistance("100", null, new PointF(1,0), out _));
    }
}
