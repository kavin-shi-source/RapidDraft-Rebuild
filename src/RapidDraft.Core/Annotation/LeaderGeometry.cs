using System.Drawing;

namespace RapidDraft.Core.Annotation;

public static class LeaderGeometry
{
    /// <summary>箭头方向：从第二个折点指向首点（箭头尖端在首点，指向被标注对象）。</summary>
    public static PointF ArrowDirection(LeaderItem leader)
    {
        List<PointF> pts = leader.EffectivePoints;
        PointF start = pts[0];
        PointF second = pts.Count > 1 ? pts[1] : leader.End;
        float dx = start.X - second.X;
        float dy = start.Y - second.Y;
        float len = MathF.Sqrt(dx * dx + dy * dy);
        return len > 1e-6f ? new PointF(dx / len, dy / len) : new PointF(1f, 0f);
    }

    public static float ArrowSize(LeaderItem leader) => leader.TextSize * 0.7f;
}
