using System.Drawing;
using System.Globalization;

namespace RapidDraft.Core.Dimension;

/// <summary>标注的几何计算结果：尺寸线、延伸线、箭头、文字。供画布与导出共用。</summary>
public sealed class DimensionGeometry
{
    public float Value { get; private set; }
    public PointF Start { get; private set; }   // 尺寸线起点（A'）
    public PointF End { get; private set; }     // 尺寸线终点（B'）
    public PointF Ext1Start { get; private set; }
    public PointF Ext1End { get; private set; }
    public PointF Ext2Start { get; private set; }
    public PointF Ext2End { get; private set; }
    public PointF TextPosition { get; private set; }
    public float TextRotation { get; private set; }
    public PointF Dir { get; private set; }     // A→B 单位方向
    public PointF Normal { get; private set; }  // 左法线（90° 逆时针）
    public float TextSize { get; private set; }
    public float ArrowSize { get; private set; }
    public string Text { get; private set; } = "";

    /// <summary>实心箭头多边形（tip 为箭头尖端，dir 指向测量长度方向）。</summary>
    public static List<PointF> FilledArrow(PointF tip, PointF dir, float size)
    {
        float w = size * 0.4f;
        var basePoint = new PointF(tip.X - dir.X * size, tip.Y - dir.Y * size);
        return new List<PointF>
        {
            tip,
            new PointF(basePoint.X - dir.Y * w, basePoint.Y + dir.X * w),
            new PointF(basePoint.X + dir.Y * w, basePoint.Y - dir.X * w)
        };
    }

    public static DimensionGeometry Compute(DimensionItem item, DimensionStyle style)
    {
        var g = new DimensionGeometry();
        float dx = item.Second.X - item.First.X;
        float dy = item.Second.Y - item.First.Y;
        float len = MathF.Sqrt(dx * dx + dy * dy);

        g.Dir = len > 1e-6f ? new PointF(dx / len, dy / len) : new PointF(1f, 0f);
        g.Normal = new PointF(-g.Dir.Y, g.Dir.X);   // 左法线（Y 向上，90° 逆时针）
        g.Value = len;

        float offset = (item.LinePosition.X - item.First.X) * g.Normal.X
                     + (item.LinePosition.Y - item.First.Y) * g.Normal.Y;
        float sign = offset >= 0f ? 1f : -1f;

        g.Start = new PointF(item.First.X + g.Normal.X * offset, item.First.Y + g.Normal.Y * offset);
        g.End = new PointF(item.Second.X + g.Normal.X * offset, item.Second.Y + g.Normal.Y * offset);

        float origin = sign * style.OriginOffset;
        float beyond = sign * style.ExtensionBeyond;
        g.Ext1Start = new PointF(item.First.X + g.Normal.X * origin, item.First.Y + g.Normal.Y * origin);
        g.Ext1End = new PointF(g.Start.X + g.Normal.X * beyond, g.Start.Y + g.Normal.Y * beyond);
        g.Ext2Start = new PointF(item.Second.X + g.Normal.X * origin, item.Second.Y + g.Normal.Y * origin);
        g.Ext2End = new PointF(g.End.X + g.Normal.X * beyond, g.End.Y + g.Normal.Y * beyond);

        g.TextPosition = new PointF((g.Start.X + g.End.X) / 2f, (g.Start.Y + g.End.Y) / 2f);
        g.TextRotation = MathF.Atan2(g.Dir.Y, g.Dir.X);
        g.TextSize = item.TextSize;
        g.ArrowSize = item.TextSize * 0.7f;
        g.Text = item.UserText ?? (g.Value.ToString("0", CultureInfo.InvariantCulture)
                                   + (style.ShowUnit ? " mm" : ""));
        return g;
    }
}
