using System.Drawing;

namespace RapidDraft.Core.Annotation;

/// <summary>一条引线标注：Start 指向对象（箭头），End 放置文字。</summary>
public sealed class LeaderItem
{
    public string Id { get; set; } = "";

    public PointF Start { get; set; }

    public PointF End { get; set; }

    public string Text { get; set; } = "";

    public float TextSize { get; set; } = 140f;

    public LeaderItem Clone() => new LeaderItem { Id = Id, Start = Start, End = End, Text = Text, TextSize = TextSize };
}
