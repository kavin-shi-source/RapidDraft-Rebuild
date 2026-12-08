using System.Drawing;
using RapidDraft.Core.Annotation;
using RapidDraft.Core.Dimension;
using RapidDraft.Core.Export;
using RapidDraft.Core.Geometry;
using RapidDraft.Core.Rendering;
using RapidDraft.Core.Serialization;
using netDxf;
using Xunit;

namespace RapidDraft.Core.Tests;

public class DimensionTextTests
{
    [Theory]
    [InlineData("舞台宽度 <> Stage", "舞台宽度 12000 mm Stage")]
    [InlineData("主屏 Main LED", "主屏 Main LED")]
    [InlineData("", "12000 mm")]
    public void TextOverridePreservesMeasuredValue(string input, string expected)
    {
        var item = new DimensionItem { First = new PointF(0, 0), Second = new PointF(12000, 0),
            LinePosition = new PointF(0, 500), UserText = input };
        var geometry = DimensionGeometry.Compute(item, new DimensionStyle());
        Assert.Equal(12000f, geometry.Value);
        Assert.Equal(expected, geometry.Text);
    }

    [Fact]
    public void MixedLanguageSurvivesProjectAndDxfRoundTrip()
    {
        var project = new ProjectFile();
        project.Scene.Dimensions.Add(new DimensionItem { Id = "test", First = new(0, 0), Second = new(12000, 0),
            LinePosition = new(0, 500), UserText = "舞台宽度 <> Stage" });
        var reopened = ProjectSerializer.Deserialize(ProjectSerializer.Serialize(project));
        Assert.Equal("舞台宽度 <> Stage", Assert.Single(reopened.Scene.Dimensions).UserText);
        var dto = ExportSceneDto.From(RenderModel.From(reopened.Source), reopened.Scene);
        using var stream = new MemoryStream();
        DxfRenderer.Write(dto, stream);
        stream.Position = 0;
        var drawing = DxfDocument.Load(stream);
        Assert.NotNull(drawing);
        var text = Assert.Single(drawing!.Entities.Texts);
        Assert.Equal("舞台宽度 12000 mm Stage", text.Value);
        Assert.Equal(DrawingTypography.Family, text.Style.FontFamilyName);
        var svg = SvgRenderer.Render(dto);
        Assert.Contains(DrawingTypography.Family, svg);
        Assert.Contains(text.Value, svg);
    }

    [Theory]
    [InlineData(SnapKind.Endpoint, "端点")]
    [InlineData(SnapKind.Midpoint, "中点")]
    [InlineData(SnapKind.Nearest, "最近点")]
    [InlineData(SnapKind.Intersection, "交点")]
    [InlineData(SnapKind.Perpendicular, "垂足")]
    public void SnapHintsAreChinese(SnapKind kind, string expected) =>
        Assert.Equal(expected, SnapEngine.DisplayName(kind));
}
