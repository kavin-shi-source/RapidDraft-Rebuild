using System.Drawing;
using RapidDraft.Core.Rendering;

namespace RapidDraft.Core.Geometry;

/// <summary>局部详图变换：复制圆内（全部点落在圆内）的折线，绕圆心按 factor 放大，平移到 destination。</summary>
public static class DetailView
{
    public static List<RenderPolyline> Generate(
        IReadOnlyList<RenderPolyline> source, PointF center, float radius, float factor, PointF destination)
    {
        var result = new List<RenderPolyline>();
        if (factor <= 0f)
        {
            return result;
        }
        foreach (RenderPolyline rp in source)
        {
            if (rp.Points.Count < 2 || !rp.Points.All(p => Distance(p, center) <= radius + 1e-6f))
            {
                continue;
            }
            var pts = rp.Points
                .Select(p => new PointF(destination.X + (p.X - center.X) * factor, destination.Y + (p.Y - center.Y) * factor))
                .ToList();
            result.Add(new RenderPolyline
            {
                ObjectId = rp.ObjectId + "-detail",
                View = rp.View,
                Closed = rp.Closed,
                HiddenLine = rp.HiddenLine,
                Points = pts
            });
        }
        return result;
    }

    private static float Distance(PointF a, PointF b)
    {
        float dx = a.X - b.X;
        float dy = a.Y - b.Y;
        return MathF.Sqrt(dx * dx + dy * dy);
    }
}
