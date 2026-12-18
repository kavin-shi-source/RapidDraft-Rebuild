using System.Drawing;
using RapidDraft.Core.Rendering;

namespace RapidDraft.Core.Geometry;

public sealed record GeometryCheckIssue(string Id, string Category, string Description, bool Repairable, string ObjectId);

/// <summary>几何检查：检测开放路径（首尾接近但未闭合）与退化轮廓。</summary>
public static class GeometryChecker
{
    private static readonly NetTopologySuite.Geometries.GeometryFactory Factory = new();

    public static bool CanClose(RenderPolyline path, float tolerance) =>
        !path.Closed && path.Curve == null && path.Points.Count >= 4 &&
        Distance(path.Points[0], path.Points[^1]) <= tolerance &&
        ValidRing(path.Points, path.Points.Count - 1);

    // Test exactly the ring the repair command would commit, excluding its near-duplicate endpoint.
    private static bool ValidRing(IReadOnlyList<PointF> points, int count)
    {
        if (count > 1 && points[0] == points[count - 1]) count--;
        if (count < 3) return false;
        var ring = new NetTopologySuite.Geometries.Coordinate[count + 1];
        for (int i = 0; i < count; i++)
        {
            var point = points[i];
            if (!float.IsFinite(point.X) || !float.IsFinite(point.Y) ||
                point == points[(i + 1) % count]) return false;
            ring[i] = new(point.X, point.Y);
        }
        ring[count] = ring[0].Copy();
        var polygon = Factory.CreatePolygon(ring);
        return polygon.Area > 1e-9 && polygon.IsValid;
    }

    public static List<GeometryCheckIssue> Inspect(IReadOnlyList<RenderPolyline> polylines, float closeTolerance = 1f)
    {
        var issues = new List<GeometryCheckIssue>();
        foreach (RenderPolyline p in polylines)
        {
            if (p.Points.Count < 2)
            {
                issues.Add(new GeometryCheckIssue(p.ObjectId, "退化", "轮廓点数不足，无法绘制。", false, p.ObjectId));
                continue;
            }
            if (p.Closed && !ValidRing(p.Points, p.Points.Count))
                issues.Add(new GeometryCheckIssue(p.PathId, "无效闭合轮廓", "面积为零、重复边或交叉，请手工复核。", false, p.ObjectId));
            if (!p.Closed && Distance(p.Points[0], p.Points[^1]) <= closeTolerance)
            {
                bool repairable = CanClose(p, closeTolerance);
                issues.Add(new GeometryCheckIssue(p.ObjectId, "开放路径",
                    repairable ? "首尾接近，可确认闭合。" : "首尾接近，请手工复核。", repairable, p.ObjectId));
            }
        }
        return issues;
    }

    private static float Distance(PointF a, PointF b)
    {
        float dx = a.X - b.X;
        float dy = a.Y - b.Y;
        return MathF.Sqrt(dx * dx + dy * dy);
    }
}
