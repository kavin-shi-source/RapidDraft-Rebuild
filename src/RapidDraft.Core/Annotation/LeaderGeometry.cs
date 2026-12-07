using System.Drawing;

namespace RapidDraft.Core.Annotation;

public static class LeaderGeometry
{
    /// <summary>箭头方向：从 End 指向 Start（箭头尖端在 Start，指向被标注对象）。</summary>
    public static PointF ArrowDirection(LeaderItem leader)
    {
        float dx = leader.Start.X - leader.End.X;
        float dy = leader.Start.Y - leader.End.Y;
        float len = MathF.Sqrt(dx * dx + dy * dy);
        return len > 1e-6f ? new PointF(dx / len, dy / len) : new PointF(1f, 0f);
    }

    public static float ArrowSize(LeaderItem leader) => leader.TextSize * 0.7f;
}
