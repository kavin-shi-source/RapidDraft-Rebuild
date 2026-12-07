using System.Drawing;

namespace RapidDraft.Core.Dimension;

/// <summary>排齐脚点：把线性尺寸的脚点（测量点）对齐到一条基准线，测量值与尺寸线保持原位。</summary>
public static class DimensionFeetAlignment
{
    public static bool CanAlign(DimensionItem item)
        => item.Kind == "Aligned" && Distance(item.First, item.Second) > 0.001f;

    public static bool IsHorizontal(DimensionItem item)
        => Math.Abs(item.Second.Y - item.First.Y) <= Math.Abs(item.Second.X - item.First.X);

    /// <summary>水平尺寸 → 脚点对齐到 Y=baseline.Y；垂直尺寸 → 对齐到 X=baseline.X。</summary>
    public static DimensionItem Align(DimensionItem item, PointF baseline)
    {
        var r = item.Clone();
        if (IsHorizontal(item))
        {
            r.First = new PointF(item.First.X, baseline.Y);
            r.Second = new PointF(item.Second.X, baseline.Y);
        }
        else
        {
            r.First = new PointF(baseline.X, item.First.Y);
            r.Second = new PointF(baseline.X, item.Second.Y);
        }
        return r;
    }

    private static float Distance(PointF a, PointF b)
    {
        float dx = a.X - b.X;
        float dy = a.Y - b.Y;
        return MathF.Sqrt(dx * dx + dy * dy);
    }
}
