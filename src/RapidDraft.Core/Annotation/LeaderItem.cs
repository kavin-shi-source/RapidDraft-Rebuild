using System.Drawing;

namespace RapidDraft.Core.Annotation;

/// <summary>一条引线标注：箭头指向对象（首点），文字放在末点；可多折。</summary>
public sealed class LeaderItem
{
    public string Id { get; set; } = "";

    public PointF Start { get; set; }

    public PointF End { get; set; }

    public string Text { get; set; } = "";

    public float TextSize { get; set; } = 140f;

    /// <summary>多折点（可选）；非空且 ≥2 时覆盖 Start/End。</summary>
    public List<PointF>? Points { get; set; }

    /// <summary>实际折点（首点为箭头、末点为文字）。</summary>
    public List<PointF> EffectivePoints
        => (Points != null && Points.Count >= 2) ? Points : new List<PointF> { Start, End };

    public LeaderItem Clone() => new LeaderItem
    {
        Id = Id,
        Start = Start,
        End = End,
        Text = Text,
        TextSize = TextSize,
        Points = Points != null ? new List<PointF>(Points) : null
    };

    public void Translate(float dx, float dy)
    {
        Start = new PointF(Start.X + dx, Start.Y + dy);
        End = new PointF(End.X + dx, End.Y + dy);
        if (Points != null)
        {
            for (int i = 0; i < Points.Count; i++)
            {
                Points[i] = new PointF(Points[i].X + dx, Points[i].Y + dy);
            }
        }
    }
}
