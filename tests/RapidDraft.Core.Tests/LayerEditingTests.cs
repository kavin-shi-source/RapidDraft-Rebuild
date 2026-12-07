using System.Drawing;
using RapidDraft.Core.Annotation;
using RapidDraft.Core.Export;
using RapidDraft.Core.Geometry;
using RapidDraft.Core.Rendering;
using RapidDraft.Core.Serialization;
using Xunit;

namespace RapidDraft.Core.Tests;

public class LayerEditingTests
{
    [Fact]
    public void HiddenLayerIsExcludedAndDefinitionsPersist()
    {
        var scene=new CanvasScene();
        scene.LayerDefinitions.Add(new ExportLayerInfo{Id="hide",Name="隐藏",Visible=false});
        scene.LayerDefinitions.Add(new ExportLayerInfo{Id="color",Name="彩色",ColorHex="#123456",Locked=true});
        var a=DrawingPathEditor.Create(new[]{new PointF(0,0),new PointF(100,0)},false)!;
        var b=DrawingPathEditor.Create(new[]{new PointF(1000,0),new PointF(2000,0)},false)!;
        scene.DrawnPaths.Add(a);scene.DrawnPaths.Add(b);
        scene.LayerAssignments[a.PathId]="hide";scene.LayerAssignments[b.PathId]="color";
        var loaded=ProjectSerializer.Deserialize(ProjectSerializer.Serialize(new ProjectFile{Scene=scene})).Scene;
        var dto=ExportSceneDto.From(new RenderModel(),loaded);
        var visible=Assert.Single(dto.Polylines);
        Assert.Equal("#123456",visible.ColorHex);Assert.True(visible.Locked);
        Assert.Equal(1000f,dto.Bounds.Left);
        Assert.Contains("#123456",SvgRenderer.Render(dto));
        Assert.Equal(2,loaded.DrawnPaths.Count);
    }
}
