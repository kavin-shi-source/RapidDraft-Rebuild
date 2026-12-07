using System.Drawing;
using RapidDraft.Core.Rendering;

namespace RapidDraft.Core.Geometry;

public enum SnapKind { Endpoint, Midpoint, Nearest }

public readonly record struct SnapResult(PointF Point, SnapKind Kind);

/// <summary>Resolve drawing-space pointer coordinates against visible polylines.</summary>
public static class SnapEngine
{
    public static SnapResult? Find(IReadOnlyList<RenderPolyline> polylines, PointF pointer, float tolerance)
    {
        if (!float.IsFinite(tolerance) || tolerance <= 0f) return null;
        SnapResult? anchor = null, nearest = null;
        float anchorDistance = tolerance * tolerance, nearestDistance = anchorDistance;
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
                Consider(new PointF(a.X + t * dx, a.Y + t * dy), SnapKind.Nearest);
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
            else if (d < anchorDistance || (d == anchorDistance && (anchor == null || kind == SnapKind.Endpoint)))
            {
                anchorDistance = d;
                anchor = new SnapResult(point, kind);
            }
        }
    }
}
