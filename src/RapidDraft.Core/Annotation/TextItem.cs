using System.Drawing;

namespace RapidDraft.Core.Annotation;

/// <summary>一条独立文字标注。</summary>
public sealed class TextItem
{
    public string Id { get; set; } = "";

    public PointF Position { get; set; }

    public string Value { get; set; } = "";

    public float Size { get; set; } = 140f;

    /// <summary>旋转角（弧度）。</summary>
    public float Rotation { get; set; }

    public TextItem Clone() => new TextItem { Id = Id, Position = Position, Value = Value, Size = Size, Rotation = Rotation };

    public void Translate(float dx, float dy) => Position = new PointF(Position.X + dx, Position.Y + dy);
}
