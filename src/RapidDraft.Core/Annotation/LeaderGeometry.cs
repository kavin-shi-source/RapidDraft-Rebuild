using System.Drawing;

namespace RapidDraft.Core.Annotation;

public static class LeaderGeometry
{
    /// <summary>FilledArrow takes the direction from the tip towards the base.</summary>
    public static PointF ArrowDirection(LeaderItem leader)
    {
        var points = leader.EffectivePoints;
        for (int i = 1; i < points.Count; ++i)
        {
            double dx = (double)points[i].X - points[0].X, dy = (double)points[i].Y - points[0].Y;
            double length = Math.Sqrt(dx * dx + dy * dy);
            if (length > 0) return new PointF((float)(dx / length), (float)(dy / length));
        }
        return new PointF(1, 0);
    }

    public static List<PointF> Arrow(LeaderItem leader) =>
        RapidDraft.Core.Dimension.DimensionGeometry.FilledArrow(leader.EffectivePoints[0],
            ArrowDirection(leader), ArrowSize(leader));

    public static float ArrowSize(LeaderItem leader) => leader.TextSize * 0.7f;
}
