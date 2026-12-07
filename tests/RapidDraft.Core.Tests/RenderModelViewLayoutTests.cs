using RapidDraft.Core.Document;
using RapidDraft.Core.Rendering;
using Xunit;

namespace RapidDraft.Core.Tests;

public class RenderModelViewLayoutTests
{
    [Fact]
    public void From_SeparatesViewsHorizontally()
    {
        var doc = new ContourDocument();
        doc.Polylines.Add(new ContourPolyline { View = "顶视图", Closed = false, Points = { new float[] { 0, 0 }, new float[] { 100, 100 } } });
        doc.Polylines.Add(new ContourPolyline { View = "前视图", Closed = false, Points = { new float[] { 0, 0 }, new float[] { 100, 100 } } });
        doc.Polylines.Add(new ContourPolyline { View = "左视图", Closed = false, Points = { new float[] { 0, 0 }, new float[] { 50, 50 } } });

        var model = RenderModel.From(doc);

        var top = model.Polylines.First(p => p.View == "顶视图");
        var front = model.Polylines.First(p => p.View == "前视图");
        var left = model.Polylines.First(p => p.View == "左视图");

        float topMaxX = top.Points.Max(p => p.X);
        float frontMinX = front.Points.Min(p => p.X);
        float frontMaxX = front.Points.Max(p => p.X);
        float leftMinX = left.Points.Min(p => p.X);

        // 顶视图靠左，前视图在顶视图右侧，左视图在最右
        Assert.Equal(0f, top.Points.Min(p => p.X));
        Assert.True(frontMinX > topMaxX, "前视图应在顶视图右侧");
        Assert.True(leftMinX > frontMaxX, "左视图应在前视图右侧");
    }
}
