using System.Drawing;
using RapidDraft.Core.Export;
using RapidDraft.Core.Rendering;
using Xunit;

namespace RapidDraft.Core.Tests;

public class ExportDtoTests
{
    private static RenderModel ModelWith(bool hidden)
    {
        var doc = new Document.ContourDocument
        {
            Polylines =
            {
                new Document.ContourPolyline
                {
                    ObjectId = "a",
                    View = "顶视图",
                    Closed = true,
                    HiddenLine = hidden,
                    Points = { new float[] { 0, 0 }, new float[] { 10, 0 }, new float[] { 10, 10 } }
                }
            }
        };
        return RenderModel.From(doc);
    }

    [Fact]
    public void From_HiddenLineIsDashedAndNarrower()
    {
        var dto = ExportSceneDto.From(ModelWith(hidden: true));
        var p = Assert.Single(dto.Polylines);
        Assert.True(p.Dashed);
        Assert.Equal(ExportSceneDto.DefaultWidth * ExportSceneDto.HiddenLineWidthFactor, p.Width, 4);
    }

    [Fact]
    public void From_NormalLineIsSolidAndFullWidth()
    {
        var dto = ExportSceneDto.From(ModelWith(hidden: false));
        var p = Assert.Single(dto.Polylines);
        Assert.False(p.Dashed);
        Assert.Equal(ExportSceneDto.DefaultWidth, p.Width, 4);
    }

    [Fact]
    public void From_CarriesLayerClosedFadeBounds()
    {
        var dto = ExportSceneDto.From(ModelWith(hidden: false));
        var p = Assert.Single(dto.Polylines);
        Assert.Equal("0", p.CadLayer);
        Assert.True(p.Closed);
        Assert.Equal(100f, p.Fade);
        Assert.Equal(3, p.Points.Count);
        Assert.Equal(new RectangleF(0, 0, 10, 10), dto.Bounds);
    }
}
