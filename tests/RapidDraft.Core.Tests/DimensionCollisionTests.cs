using System.Drawing;
using RapidDraft.Core.Dimension;
using RapidDraft.Core.Export;
using RapidDraft.Core.Serialization;
using Xunit;

namespace RapidDraft.Core.Tests;

public class DimensionCollisionTests
{
    private static readonly DimensionStyle Style = new();
    private static DimensionItem Horizontal(float a, float b) => new()
    {
        Kind = "Horizontal", First = new(a, 0), Second = new(b, 0),
        LinePosition = new(0, 500), TextSize = 100f
    };

    [Fact]
    public void DenseContinuousLabelsSeparateWithoutChangingBaselineOrValue()
    {
        var a = Horizontal(0, 100);
        var b = Horizontal(100, 200);
        var plan = DimensionCollisionLayout.Plan(new[] { a, b }, new[] { b }, Style);
        Assert.Equal(0, plan.Unresolved);
        Assert.True(plan.Changes.ContainsKey(b));
        b.TextDisplacement = plan.Changes[b];
        var ga = DimensionGeometry.Compute(a, Style);
        var gb = DimensionGeometry.Compute(b, Style);
        Assert.False(DimensionCollisionLayout.LabelBounds(ga).IntersectsWith(DimensionCollisionLayout.LabelBounds(gb)));
        Assert.Equal(100f, gb.Value);
        Assert.Equal(500f, gb.Start.Y);
        Assert.Equal(new PointF(100, 0), b.First);
        Assert.Equal(new PointF(200, 0), b.Second);
        Assert.True(gb.Lines.Count > ga.Lines.Count);
    }

    [Fact]
    public void DistantLabelsAreNotMoved()
    {
        var a = Horizontal(0, 2000);
        var b = Horizontal(10000, 12000);
        var plan = DimensionCollisionLayout.Plan(new[] { a, b }, new[] { a, b }, Style);
        Assert.Empty(plan.Changes);
        Assert.Equal(0, plan.Unresolved);
    }

    [Fact]
    public void ManualTextPositionSurvivesSaveAndExtendsExportBounds()
    {
        var item = Horizontal(0, 2000);
        item.UserText = "主屏 Stage <>";
        var position = new PointF(1000, 3000);
        item.TextDisplacement = DimensionCollisionLayout.DisplacementTo(item, Style, position);
        var project = new ProjectFile();
        project.Scene.Dimensions.Add(item);
        var saved = Assert.Single(ProjectSerializer.Deserialize(ProjectSerializer.Serialize(project)).Scene.Dimensions);
        var geometry = DimensionGeometry.Compute(saved, Style);
        Assert.Equal(position, geometry.TextPosition);
        Assert.Equal(2000f, geometry.Value);
        Assert.Equal("主屏 Stage 2000 mm", geometry.Text);
        var dto = new ExportSceneDto { Bounds = new RectangleF(0, 0, 2000, 500) };
        dto.Dimensions.Add(geometry);
        Assert.True(dto.BoundsIncludingDimensions().Bottom > 3000);
    }
}
