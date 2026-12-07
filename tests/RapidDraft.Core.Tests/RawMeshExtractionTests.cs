using RapidDraft.Core.Rendering;
using Xunit;

namespace RapidDraft.Core.Tests;

public class RawMeshExtractionTests
{
    // 两个共边三角形：一个朝 +Z（前），一个朝 -Z（后），构成前/后面分界
    private static RawMeshObject Fold()
    {
        return new RawMeshObject
        {
            Id = "fold",
            Vertices =
            {
                new float[] { 0, 0, 0 },
                new float[] { 100, 0, 0 },
                new float[] { 50, 50, 0 },
                new float[] { 50, -50, 0 }
            },
            Faces = { new[] { 0, 1, 2 }, new[] { 0, 3, 1 } },
            Normals = { new float[] { 0, 0, 1 }, new float[] { 0, 0, -1 } }
        };
    }

    [Fact]
    public void Extract_FrontBackBoundary_ReturnsSharedEdge()
    {
        var result = SilhouetteExtractor.Extract(Fold(), "顶视图");
        Assert.Single(result); // 只有 AB 一条前/后面分界边
        Assert.Equal("顶视图", result[0].View);
    }

    [Fact]
    public void Extract_SingleOpenTriangle_ReturnsNoSilhouette()
    {
        var obj = new RawMeshObject
        {
            Id = "tri",
            Vertices = { new float[] { 0, 0, 0 }, new float[] { 100, 0, 0 }, new float[] { 0, 100, 0 } },
            Faces = { new[] { 0, 1, 2 } },
            Normals = { new float[] { 0, 0, 1 } }
        };
        // 开放单三角形全是 t==1 边界边，不构成剪影
        Assert.Empty(SilhouetteExtractor.Extract(obj, "顶视图"));
    }

    [Fact]
    public void BuildDocument_ProducesDocument()
    {
        var doc = SilhouetteExtractor.BuildDocument(new[] { Fold() });
        Assert.NotEmpty(doc.Polylines);
    }
}
