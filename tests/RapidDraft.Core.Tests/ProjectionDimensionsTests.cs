using RapidDraft.Core.Dimension;
using RapidDraft.Core.Document;
using Xunit;

namespace RapidDraft.Core.Tests;

public class ProjectionDimensionsTests
{
    [Fact]
    public void ToDimensions_ExtractsAxes()
    {
        var doc = new ContourDocument
        {
            DrawingObjects =
            {
                new DrawingObjectInfo
                {
                    Id = "obj-1",
                    ProjectionDimensions =
                    {
                        new ProjectionDimensionInfo
                        {
                            Center = new float[] { 50, 50 },
                            Axes =
                            {
                                new ProjectionDimensionAxis { A = new float[] { 0, 0 }, B = new float[] { 100, 0 } },
                                new ProjectionDimensionAxis { A = new float[] { 0, 0 }, B = new float[] { 0, 200 } }
                            }
                        }
                    }
                }
            }
        };
        var dims = ProjectionDimensions.ToDimensions(doc);
        Assert.Equal(2, dims.Count);
        Assert.Equal(100f, DimensionGeometry.Compute(dims[0], new DimensionStyle()).Value, 1);
        Assert.Equal(200f, DimensionGeometry.Compute(dims[1], new DimensionStyle()).Value, 1);
    }

    [Fact]
    public void ToDimensions_EmptyDocumentReturnsEmpty()
    {
        Assert.Empty(ProjectionDimensions.ToDimensions(new ContourDocument()));
    }
}
