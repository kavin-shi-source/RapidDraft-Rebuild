using System.Drawing;
using RapidDraft.Core.Rendering;

namespace RapidDraft.Core.Geometry;

public enum SnapKind { Endpoint, Midpoint, Nearest, Intersection, Perpendicular }

public readonly record struct SnapResult(PointF Point, SnapKind Kind);

/// <summary>Resolve drawing-space pointer coordinates against visible polylines.</summary>
public static class SnapEngine
{
    public static string DisplayName(SnapKind kind) => kind switch
    {
        SnapKind.Endpoint => "端点",
        SnapKind.Midpoint => "中点",
        SnapKind.Nearest => "最近点",
        SnapKind.Intersection => "交点",
        SnapKind.Perpendicular => "垂足",
        _ => "捕捉点"
    };

    public static SnapResult? Find(IReadOnlyList<RenderPolyline> polylines, PointF pointer, float tolerance, PointF? reference = null)
    {
        if (!float.IsFinite(tolerance) || tolerance <= 0f) return null;
        SnapResult? anchor = null, nearest = null;
        float anchorDistance = tolerance * tolerance, nearestDistance = anchorDistance;
        var localSegments = new List<(PointF A, PointF B)>();
        foreach (RenderPolyline poly in polylines)
        {
            if (poly.HiddenLine) continue;
            var points = poly.Points;
            foreach (PointF p in points) Consider(p, SnapKind.Endpoint);
            int count = poly.Closed ? points.Count : points.Count - 1;
            for (int i = 0; i < count; i++)
            {
                PointF a = points[i], b = points[(i + 1) % points.Count];
                float dx = b.X - a.X, dy = b.Y - a.Y;
                float lengthSquared = dx * dx + dy * dy;
                if (lengthSquared <= 1e-12f) continue;
                Consider(new PointF(a.X + dx * 0.5f, a.Y + dy * 0.5f), SnapKind.Midpoint);
                float t = Math.Clamp(((pointer.X - a.X) * dx + (pointer.Y - a.Y) * dy) / lengthSquared, 0f, 1f);
                var closest = new PointF(a.X + t * dx, a.Y + t * dy);
                Consider(closest, SnapKind.Nearest);
                float ex = closest.X - pointer.X, ey = closest.Y - pointer.Y;
                if (ex * ex + ey * ey > tolerance * tolerance) continue;
                localSegments.Add((a, b));
                if (reference is PointF origin)
                {
                    double vx = (double)b.X - a.X, vy = (double)b.Y - a.Y;
                    double u = (((double)origin.X - a.X) * vx + ((double)origin.Y - a.Y) * vy) / (vx * vx + vy * vy);
                    if (u >= 0d && u <= 1d) Consider(new PointF((float)(a.X + u * vx), (float)(a.Y + u * vy)), SnapKind.Perpendicular);
                }
            }
        }
        // Only segments already within the pointer aperture are paired. Bound the
        // quadratic work in very dense drawings; existing snap modes still work.
        if (localSegments.Count <= 256)
        {
            for (int i = 0; i < localSegments.Count; i++)
            for (int j = i + 1; j < localSegments.Count; j++)
            {
                var (a, b) = localSegments[i];
                var (c, d) = localSegments[j];
                double rx = b.X - a.X, ry = b.Y - a.Y, sx = d.X - c.X, sy = d.Y - c.Y;
                double det = rx * sy - ry * sx;
                if (Math.Abs(det) <= 1e-10 * Math.Sqrt((rx * rx + ry * ry) * (sx * sx + sy * sy))) continue;
                double qx = c.X - a.X, qy = c.Y - a.Y;
                double t = (qx * sy - qy * sx) / det, u = (qx * ry - qy * rx) / det;
                if (t >= 0 && t <= 1 && u >= 0 && u <= 1)
                    Consider(new PointF((float)(a.X + t * rx), (float)(a.Y + t * ry)), SnapKind.Intersection);
            }
        }
        return anchor ?? nearest;

        void Consider(PointF point, SnapKind kind)
        {
            float dx = point.X - pointer.X, dy = point.Y - pointer.Y;
            float d = dx * dx + dy * dy;
            if (kind == SnapKind.Nearest)
            {
                if (d <= nearestDistance) { nearestDistance = d; nearest = new SnapResult(point, kind); }
            }
            else if (d < anchorDistance || (d == anchorDistance && (anchor == null || kind == SnapKind.Intersection || (kind == SnapKind.Endpoint && anchor.Value.Kind != SnapKind.Intersection))))
            {
                anchorDistance = d;
                anchor = new SnapResult(point, kind);
            }
        }
    }
}
