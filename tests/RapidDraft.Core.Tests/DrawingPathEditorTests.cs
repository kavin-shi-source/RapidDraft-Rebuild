using System.Drawing;
using RapidDraft.Core.Annotation;
using RapidDraft.Core.Document;
using RapidDraft.Core.Export;
using RapidDraft.Core.Geometry;
using RapidDraft.Core.Rendering;
using RapidDraft.Core.Serialization;
using Xunit;

namespace RapidDraft.Core.Tests;

public class DrawingPathEditorTests
{
    [Fact]
    public void IndividualSourcePathsAreEditableWithoutChangingOtherViews()
    {
        var doc = new ContourDocument();
        doc.Polylines.Add(new ContourPolyline { ObjectId = "same", View = "顶视图", Points = new() { new float[] { 0,0 }, new float[] {100,0} } });
        doc.Polylines.Add(new ContourPolyline { ObjectId = "same", View = "前视图", Points = new() { new float[] { 0,0 }, new float[] {100,0} } });
        var original = RenderModel.From(doc);
        var a = original.Polylines[0]; var b = original.Polylines[1];
        Assert.NotEqual(a.PathId,b.PathId);
        var scene = new CanvasScene();
        var before = scene.Clone();
        DrawingPathEditor.Delete(scene,a);
        var moved = DrawingPathEditor.Translated(b,200,300)!;
        DrawingPathEditor.Replace(scene,moved);
        Assert.Equal(2,original.Polylines.Count);
        Assert.Equal(0f,b.Points[0].Y);
        var saved = ProjectSerializer.Deserialize(ProjectSerializer.Serialize(new ProjectFile { Source=doc, Scene=scene }));
        var effective = RenderModel.From(saved.Source).WithEdits(saved.Scene);
        var remaining = Assert.Single(effective.Polylines);
        Assert.Equal(moved.Points[0],remaining.Points[0]);
        Assert.Equal(2,original.WithEdits(before).Polylines.Count);
        Assert.Equal(moved.Points[0],Assert.Single(ExportSceneDto.From(original,scene).Polylines).Points[0]);
    }

    [Fact]
    public void NewPathsCopyMoveAndDeleteWithUniqueIdentities()
    {
        var scene = new CanvasScene();
        var rectangle = DrawingPathEditor.Rectangle(new(0,0),new(100,200))!;
        scene.DrawnPaths.Add(rectangle);
        var copied = DrawingPathEditor.Copy(scene,DrawingPathEditor.Translated(rectangle,1000,0)!,"layer");
        Assert.NotEqual(rectangle.PathId,copied.PathId);
        Assert.Equal("layer",DrawingPathEditor.LayerOf(scene,copied));
        DrawingPathEditor.Delete(scene,rectangle);
        Assert.Single(scene.DrawnPaths);
        Assert.True(copied.Closed);
        Assert.Equal(1000f,copied.Points[0].X);
        var clone=scene.Clone();
        copied.Points[0]=new(5,5);
        Assert.Equal(1000f,clone.DrawnPaths[0].Points[0].X);
    }

    [Fact]
    public void CircleHasCardinalPointsAndRejectsDegenerateInputs()
    {
        var circle=DrawingPathEditor.Ellipse(new(0,0),100,100)!;
        Assert.True(circle.Closed);
        Assert.Equal(100f,circle.Points.Max(p=>p.X),3);
        Assert.Equal(-100f,circle.Points.Min(p=>p.Y),3);
        Assert.Null(DrawingPathEditor.Ellipse(new(0,0),0,100));
        Assert.Null(DrawingPathEditor.Create(new[] { new PointF(0,0),new PointF(float.NaN,0) },false));
    }

    [Fact]
    public void CopyBatchPreservesObjectWidthsWithoutReusingSourceIds()
    {
        var scene = new CanvasScene();
        var a = DrawingPathEditor.Create(new PointF[] { new(0,0), new(100,0) }, false)!;
        var b = DrawingPathEditor.Create(new PointF[] { new(150,0), new(250,0) }, false)!;
        b.ObjectId = a.ObjectId;
        var map = new Dictionary<string,string>();
        var first = DrawingPathEditor.Copy(scene, a, "thin", map);
        var second = DrawingPathEditor.Copy(scene, b, "thin", map);
        Assert.NotEqual(first.PathId, second.PathId);
        Assert.NotEqual(a.ObjectId, first.ObjectId);
        Assert.Equal(first.ObjectId, second.ObjectId);
        Assert.Equal(250f, new RenderModel().WithEdits(scene).Bounds.Width);
        Assert.NotEqual(first.ObjectId, DrawingPathEditor.Copy(scene, a, null,
            new Dictionary<string,string>()).ObjectId);
    }
}
