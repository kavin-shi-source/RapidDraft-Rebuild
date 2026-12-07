using RapidDraft.Core.Rendering;
using Xunit;

namespace RapidDraft.Core.Tests;

public class RawMeshExtractionTests
{
    [Fact]
    public void Extract_SingleTriangle_Returns3BoundaryEdges()
    {
        var obj = new RawMeshObject
        {
            Id = "tri",
            Vertices = { new float[] { 0, 0, 0 }, new float[] { 100, 0, 0 }, new float[] { 0, 100, 0 } },
            Faces = { new[] { 0, 1, 2 } },
            Normals = { new float[] { 0, 0, 1 } }
        };
        var result = SilhouetteExtractor.Extract(obj, "顶视图");
        Assert.Equal(3, result.Count);
        Assert.All(result, p => Assert.Equal("顶视图", p.View));
    }

    [Fact]
    public void BuildDocument_ProducesPolylinesForAllViews()
    {
        var obj = new RawMeshObject
        {
            Id = "obj-1",
            Vertices = { new float[] { 0, 0, 0 }, new float[] { 100, 0, 0 }, new float[] { 0, 100, 0 } },
            Faces = { new[] { 0, 1, 2 } },
            Normals = { new float[] { 0, 0, 1 } }
        };
        var doc = SilhouetteExtractor.BuildDocument(new[] { obj });
        // 单三角形在 3 个视图各 3 条边界边
        Assert.Equal(9, doc.Polylines.Count);
        Assert.Contains(doc.Polylines, p => p.View == "顶视图");
        Assert.Contains(doc.Polylines, p => p.View == "前视图");
        Assert.Contains(doc.Polylines, p => p.View == "左视图");
    }
}
