using System.Drawing;

namespace RapidDraft.Core.Geometry;

public static class Polyline
{
    public const float Epsilon = 1e-6f;

    public static float Distance(PointF a, PointF b)
    {
        float dx = a.X - b.X;
        float dy = a.Y - b.Y;
        return MathF.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>
    /// 规范化折线：丢弃 NaN/Inf 与长度不足的点；去掉相邻重复点；
    /// 闭合折线若首尾重合则去重尾部。曲线已固化为采样点，无需摊平。
    /// </summary>
    public static List<PointF> Normalize(IReadOnlyList<float[]> points, bool closed)
    {
        var pts = new List<PointF>();
        foreach (float[]? p in points)
        {
            if (p == null || p.Length < 2)
            {
                continue;
            }
            float x = p[0];
            float y = p[1];
            if (float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(y) || float.IsInfinity(y))
            {
                continue;
            }
            var q = new PointF(x, y);
            if (pts.Count > 0 && Distance(pts[^1], q) <= Epsilon)
            {
                continue;
            }
            pts.Add(q);
        }
        if (closed && pts.Count > 1 && Distance(pts[0], pts[^1]) <= Epsilon)
        {
            pts.RemoveAt(pts.Count - 1);
        }
        return pts;
    }
}
