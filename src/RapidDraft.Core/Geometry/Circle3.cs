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
        double bx=(double)b.X-a.X,by=(double)b.Y-a.Y,cx=(double)c.X-a.X,cy=(double)c.Y-a.Y;
        double d=2*(bx*cy-by*cx);
        if (!double.IsFinite(d) || Math.Abs(d)<=1e-12*Math.Max(1,Math.Sqrt((bx*bx+by*by)*(cx*cx+cy*cy))))
        { center=default;radius=0;return false; }
        double b2=bx*bx+by*by,c2=cx*cx+cy*cy;
        double x=(b2*cy-c2*by)/d,y=(bx*c2-cx*b2)/d;
        center=new PointF((float)(a.X+x),(float)(a.Y+y));
        radius=(float)Math.Sqrt(x*x+y*y);
        return float.IsFinite(center.X)&&float.IsFinite(center.Y)&&float.IsFinite(radius)&&radius>0;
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
