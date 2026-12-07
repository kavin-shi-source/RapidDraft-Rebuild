using System.Drawing;

namespace RapidDraft.Core.Geometry;

/// <summary>多边形几何工具。</summary>
public static class Polygon
{
    /// <summary>射线法判定点是否在简单多边形内。</summary>
    public static bool Contains(IReadOnlyList<PointF> ring, PointF p)
    {
        bool inside = false;
        int n = ring.Count;
        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            PointF a = ring[i];
            PointF b = ring[j];
            if ((a.Y > p.Y) != (b.Y > p.Y) &&
                p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X)
            {
                inside = !inside;
            }
        }
        return inside;
    }
}
