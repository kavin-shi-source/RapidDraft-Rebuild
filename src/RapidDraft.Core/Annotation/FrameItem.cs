using System.Drawing;

namespace RapidDraft.Core.Annotation;

/// <summary>一个图框（图纸外框 + 右下角标题栏）。</summary>
public sealed class FrameItem
{
    public string Id { get; set; } = "";

    public RectangleF Bounds { get; set; }

    public string Title { get; set; } = "";

    public FrameItem Clone() => new FrameItem { Id = Id, Bounds = Bounds, Title = Title };

    public void Translate(float dx, float dy)
        => Bounds = new RectangleF(Bounds.Left + dx, Bounds.Top + dy, Bounds.Width, Bounds.Height);
}
