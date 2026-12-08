using System.Drawing;

namespace RapidDraft.Core.Dimension;

/// <summary>一条线性（对齐）标注的用户数据。M2 先支持 Aligned。</summary>
public sealed class DimensionItem
{
    public string Id { get; set; } = "";

    /// <summary>标注类型：Aligned（本阶段）。</summary>
    public string Kind { get; set; } = "Aligned";

    /// <summary>第一个测量点。</summary>
    public PointF First { get; set; }

    /// <summary>第二个测量点。</summary>
    public PointF Second { get; set; }

    /// <summary>第三个测量点（角度：另一射线端点；弧长：弧终点）。</summary>
    public PointF Third { get; set; }

    /// <summary>尺寸线上的一点（决定偏移方向与距离）。</summary>
    public PointF LinePosition { get; set; }

    /// <summary>Optional angular dimension placement; null preserves legacy project behavior.</summary>
    public PointF? AngularPlacement { get; set; }

    /// <summary>可选文字覆盖；null 时显示实测值，&lt;&gt; 代表自动测量文字。</summary>
    public string? UserText { get; set; }

    public float TextSize { get; set; } = 140f;

    /// <summary>Optional text displacement in model mm, relative to its normal position. Measurement anchors stay fixed.</summary>
    public PointF? TextDisplacement { get; set; }

    public DimensionItem Clone() => new DimensionItem
    {
        Id = Id,
        Kind = Kind,
        First = First,
        Second = Second,
        Third = Third,
        LinePosition = LinePosition,
        AngularPlacement = AngularPlacement,
        UserText = UserText,
        TextSize = TextSize,
        TextDisplacement = TextDisplacement
    };

    public void Translate(float dx, float dy)
    {
        First = new PointF(First.X + dx, First.Y + dy);
        Second = new PointF(Second.X + dx, Second.Y + dy);
        Third = new PointF(Third.X + dx, Third.Y + dy);
        LinePosition = new PointF(LinePosition.X + dx, LinePosition.Y + dy);
        if (AngularPlacement is PointF p) AngularPlacement = new PointF(p.X + dx, p.Y + dy);
    }
}
