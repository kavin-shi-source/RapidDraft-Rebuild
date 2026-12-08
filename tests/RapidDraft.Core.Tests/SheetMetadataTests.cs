using System.Drawing;
using RapidDraft.Core.Annotation;
using RapidDraft.Core.Export;
using RapidDraft.Core.Serialization;
using Xunit;

namespace RapidDraft.Core.Tests;

public class SheetMetadataTests
{
    [Fact]
    public void StructuredFrameReservesBottomStripAndPersistsMetadata()
    {
        var content=new RectangleF(0,0,12000,4000);
        var frame=new FrameItem{Structured=true,Bounds=FrameGeometry.Around(content,500),
            Title="舞台工程",DrawingName="正视图",SheetNumber="A-01",ScaleNote="1:50",Designer="设计师",Date="2026-12-08"};
        var title=FrameGeometry.Layout(frame);
        Assert.True(title.Bounds.Bottom<content.Top);
        Assert.Equal(frame.Bounds.Right,title.Bounds.Right);
        Assert.Equal(4,title.Lines.Count);
        Assert.Equal(6,title.Labels.Count);
        var project=new ProjectFile();project.Scene.Frames.Add(frame);
        var restored=Assert.Single(ProjectSerializer.Deserialize(ProjectSerializer.Serialize(project)).Scene.Frames);
        Assert.Equal("A-01",restored.SheetNumber);
        var dto=new ExportSceneDto{Bounds=frame.Bounds};dto.Frames.Add(restored);
        Assert.Contains("舞台工程",SvgRenderer.Render(dto));
        using var stream=new MemoryStream();DxfRenderer.Write(dto,stream);stream.Position=0;
        var doc=netDxf.DxfDocument.Load(stream);
        Assert.NotNull(doc);Assert.Contains(doc!.Entities.Texts,t=>t.Value=="图号 A-01");
    }

    [Fact]
    public void DetailCaptionAndFactorSurviveCloneAndProject()
    {
        var detail=new DetailViewItem{Label="详图 B",Factor=3,Radius=100,Destination=new(500,500)};
        Assert.Equal("详图 B ×3",detail.Clone().Caption);
        var p=new ProjectFile();p.Scene.DetailViews.Add(detail);
        var restored=Assert.Single(ProjectSerializer.Deserialize(ProjectSerializer.Serialize(p)).Scene.DetailViews);
        Assert.Equal(detail.Caption,restored.Caption);
        var dto=new ExportSceneDto();dto.DetailViews.Add(restored);
        Assert.True(dto.BoundsIncludingDimensions().Top<restored.CaptionPosition.Y);
    }
}
