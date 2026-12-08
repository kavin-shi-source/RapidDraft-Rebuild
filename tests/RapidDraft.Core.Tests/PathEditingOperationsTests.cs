using System.Drawing;
using RapidDraft.Core.Geometry;
using RapidDraft.Core.Rendering;
using Xunit;

namespace RapidDraft.Core.Tests;

public class PathEditingOperationsTests
{
    private static RenderPolyline Line(float x,float y,float a,float b)=>DrawingPathEditor.Create(new[]{new PointF(x,y),new PointF(a,b)},false)!;

    [Fact]
    public void OffsetPreservesLengthAndOriginal()
    {
        var line=Line(0,0,100,0);
        var offset=PathEditingOperations.Offset(line,new(50,30))!;
        Assert.Equal(new PointF(0,30),offset.Points[0]);
        Assert.Equal(new PointF(100,30),offset.Points[1]);
        Assert.Equal(PointF.Empty,line.Points[0]);
    }

    [Fact]
    public void TrimAndExtendUseFiniteBoundaryAndChosenEnd()
    {
        var line=Line(0,0,100,0);var boundary=Line(60,-20,60,20);
        Assert.Equal(new PointF(60,0),PathEditingOperations.TrimOrExtend(line,new(100,0),boundary,false)!.Points[1]);
        var outside=Line(150,-20,150,20);
        Assert.Equal(new PointF(150,0),PathEditingOperations.TrimOrExtend(line,new(100,0),outside,true)!.Points[1]);
        Assert.Null(PathEditingOperations.TrimOrExtend(line,new(0,0),outside,true));
        Assert.Null(PathEditingOperations.TrimOrExtend(line,new(100,0),Line(60,30,60,40),false));
    }

    [Fact]
    public void FilletAndChamferProduceValidTangentGeometry()
    {
        var a=Line(0,0,100,0);var b=Line(0,0,0,100);
        var corner=PathEditingOperations.Corner(a,b,20,true)!.Value;
        Assert.Equal(new PointF(20,0),corner.A.Points[0]);
        Assert.Equal(new PointF(0,20),corner.B.Points[0]);
        Assert.Equal(20d,corner.Connector.Curve!.RadiusX,3);
        Assert.Equal(20f,corner.Connector.Curve.Center.X,3);
        Assert.Equal(20f,corner.Connector.Curve.Center.Y,3);
        Assert.Null(PathEditingOperations.Corner(a,b,200,true));
        var chamfer=PathEditingOperations.Corner(a,b,10,false)!.Value;
        Assert.Equal(new PointF(10,0),chamfer.Connector.Points[0]);
        Assert.Equal(new PointF(0,10),chamfer.Connector.Points[1]);
    }

    [Fact]
    public void JoinReversesPathsAndRejectsDisconnectedInput()
    {
        var a=Line(0,0,100,0);var b=Line(200,0,100,0);
        var joined=PathEditingOperations.Join(new[]{a,b})!;
        Assert.Equal(new[]{new PointF(0,0),new PointF(100,0),new PointF(200,0)},joined.Points);
        Assert.Null(PathEditingOperations.Join(new[]{a,Line(200,20,300,20)}));
    }
}
