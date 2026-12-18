using System.Drawing;
using System.Text;
using netDxf;
using RapidDraft.Core.Annotation;
using RapidDraft.Core.Export;
using RapidDraft.Core.Geometry;
using RapidDraft.Core.Rendering;
using RapidDraft.Core.Serialization;
using Xunit;

namespace RapidDraft.Core.Tests;

public class DrawingCurveTests
{
    [Fact]
    public void ExactCurveMetadataAndNativeDxfEntitiesSurviveProject()
    {
        var scene=new CanvasScene();
        scene.DrawnPaths.Add(DrawingPathEditor.Ellipse(new(0,0),100,100)!);
        scene.DrawnPaths.Add(DrawingPathEditor.Ellipse(new(500,0),200,100)!);
        scene.DrawnPaths.Add(DrawingPathEditor.Arc(new(100,0),new(0,-100),new(-100,0))!);
        var saved=ProjectSerializer.Deserialize(ProjectSerializer.Serialize(new ProjectFile {Scene=scene}));
        var dto=ExportSceneDto.From(new RenderModel(),saved.Scene);
        using var ms=new MemoryStream(Encoding.UTF8.GetBytes(DxfRenderer.Render(dto)));
        var doc=DxfDocument.Load(ms)!;
        Assert.Equal(100d,Assert.Single(doc.Entities.Circles).Radius,4);
        var ellipse=Assert.Single(doc.Entities.Ellipses);
        Assert.Equal(400d,ellipse.MajorAxis,3);
        Assert.Equal(200d,ellipse.MinorAxis,3);
        var arc=Assert.Single(doc.Entities.Arcs);
        Assert.Equal(100d,arc.Radius,4);
        Assert.Equal(180d,arc.StartAngle,3);
        Assert.True(arc.EndAngle<0.01 || arc.EndAngle>359.99);
    }

    [Fact]
    public void CurvesSnapToAnalyticCentersAndQuadrants()
    {
        var p=DrawingPathEditor.Ellipse(new(20,30),100,100)!;
        Assert.Equal(SnapKind.Center,SnapEngine.Find(new[]{p},new(21,30),4)!.Value.Kind);
        Assert.Equal(SnapKind.Quadrant,SnapEngine.Find(new[]{p},new(120,30),4)!.Value.Kind);
        var moved=DrawingPathEditor.Translated(p,100,0)!;
        Assert.Equal(new PointF(120,30),moved.Curve!.Center);
        var reflected=DrawingPathEditor.Mirrored(moved,new(0,0),new(0,10))!;
        Assert.Equal(new PointF(-120,30),reflected.Curve!.Center);
    }

    [Theory]
    [InlineData(0.5f)]
    [InlineData(1f)]
    public void RotatedCircleWidthIsStableAcrossZoomAndMirror(float zoom)
    {
        const float r = 1000.3f;
        var circle = DrawingPathEditor.Ellipse(new(), r, r)!;
        var rotated = DrawingPathEditor.Rotated(circle, new(), Math.PI / 225)!;
        var mirrored = DrawingPathEditor.Mirrored(rotated, new(), new(0, 10))!;
        var file = new ProjectFile();
        file.Scene.DrawnPaths.Add(mirrored);
        var reopened = ProjectSerializer.Deserialize(ProjectSerializer.Serialize(file));
        foreach (var path in new[] { rotated, mirrored, reopened.Scene.DrawnPaths.Single() })
        {
            var left = SnapEngine.Find(new[] { path }, new(-r, 0), 8 / zoom)!.Value;
            var right = SnapEngine.Find(new[] { path }, new(r, 0), 8 / zoom)!.Value;
            Assert.Equal(SnapKind.Quadrant, right.Kind);
            Assert.Equal(0f, right.Point.Y, 3);
            var dimension = RapidDraft.Core.Dimension.DimensionGeometry.Compute(new RapidDraft.Core.Dimension.DimensionItem
                { Kind = "Horizontal", First = left.Point, Second = right.Point }, new());
            Assert.Equal(2*r, dimension.Value, 3);
            Assert.Equal("2001 mm", dimension.Text);
        }
    }
}
