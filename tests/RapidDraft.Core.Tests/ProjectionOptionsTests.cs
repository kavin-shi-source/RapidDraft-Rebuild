using RapidDraft.Core.Rendering;
using Xunit;

namespace RapidDraft.Core.Tests;

public class ProjectionOptionsTests
{
    [Fact]
    public void HiddenLinesAndCancellationAreExplicitOptions()
    {
        RawMeshObject Plane(string id,float z)=>new(){Id=id,Vertices={new float[]{0,0,z},new float[]{100,0,z},new float[]{100,100,z},new float[]{0,100,z}},Faces={new[]{0,1,2},new[]{0,2,3}}};
        var meshes=new[]{Plane("back",0),Plane("front",20)};
        Assert.DoesNotContain(HiddenLineProjection.Project(meshes,"顶视图"),p=>p.HiddenLine);
        // Identical hidden/visible outlines are deduplicated in favor of visible.
        Assert.Throws<ArgumentOutOfRangeException>(()=>HiddenLineProjection.Project(meshes,"顶视图",false,100));
        using var cancel=new CancellationTokenSource();cancel.Cancel();
        Assert.Throws<OperationCanceledException>(()=>HiddenLineProjection.Project(meshes,"顶视图",false,30,cancel.Token));
    }
}
