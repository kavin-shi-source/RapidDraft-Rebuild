using System.Drawing;
using RapidDraft.Core.Rendering;

namespace RapidDraft.Core.Geometry;

public sealed record GeometryCheckIssue(string Id, string Category, string Description, bool Repairable, string ObjectId);

/// <summary>几何检查：检测开放路径（首尾接近但未闭合）与退化轮廓。</summary>
public static class GeometryChecker
{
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
            if (!p.Closed && Distance(p.Points[0], p.Points[^1]) < closeTolerance)
            {
                issues.Add(new GeometryCheckIssue(p.ObjectId, "开放路径", "首尾点距离小于容差但未闭合，可确认闭合。", true, p.ObjectId));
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
