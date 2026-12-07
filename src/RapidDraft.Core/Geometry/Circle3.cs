using System.Drawing;

namespace RapidDraft.Core.Geometry;

/// <summary>三点定圆与圆弧采样。</summary>
public static class Circle3
{
    public static float Distance(PointF a, PointF b)
    {
        float dx = a.X - b.X;
        float dy = a.Y - b.Y;
        return MathF.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>通过三点拟合外接圆（圆心 + 半径）。三点共线返回 false。</summary>
    public static bool TryFit(PointF a, PointF b, PointF c, out PointF center, out float radius)
    {
        float d = 2f * (a.X * (b.Y - c.Y) + b.X * (c.Y - a.Y) + c.X * (a.Y - b.Y));
        if (Math.Abs(d) < 1e-9f)
        {
            center = default;
            radius = 0f;
            return false;
        }
        float a2 = a.X * a.X + a.Y * a.Y;
        float b2 = b.X * b.X + b.Y * b.Y;
        float c2 = c.X * c.X + c.Y * c.Y;
        float cx = (a2 * (b.Y - c.Y) + b2 * (c.Y - a.Y) + c2 * (a.Y - b.Y)) / d;
        float cy = (a2 * (c.X - b.X) + b2 * (a.X - c.X) + c2 * (b.X - a.X)) / d;
        center = new PointF(cx, cy);
        radius = Distance(center, a);
        return true;
    }

    /// <summary>从 start 到 end、经过 mid 的弧所对应的扫角（-2π..2π，逆时针为正）。</summary>
    public static float SweepThrough(float startAngle, float endAngle, float midAngle)
    {
        float ccw = Normalize(endAngle - startAngle);
        float midRel = Normalize(midAngle - startAngle);
        return midRel <= ccw ? ccw : ccw - MathF.Tau;
    }

    public static float Normalize(float angle)
    {
        angle %= MathF.Tau;
        return angle < 0f ? angle + MathF.Tau : angle;
    }

    /// <summary>采样圆弧（逆时针从 startAngle 扫 sweep 弧度）。</summary>
    public static List<PointF> SampleArc(PointF center, float radius, float startAngle, float sweep, int segments = 48)
    {
        var pts = new List<PointF>(segments + 1);
        for (int i = 0; i <= segments; i++)
        {
            float a = startAngle + sweep * i / segments;
            pts.Add(new PointF(center.X + radius * MathF.Cos(a), center.Y + radius * MathF.Sin(a)));
        }
        return pts;
    }
}
