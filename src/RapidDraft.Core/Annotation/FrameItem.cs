using System.Drawing;

namespace RapidDraft.Core.Annotation;

/// <summary>一个图框（图纸外框 + 右下角标题栏）。</summary>
public sealed class FrameItem
{
    public string Id { get; set; } = "";

    public RectangleF Bounds { get; set; }

    public string Title { get; set; } = "";

    public bool Structured { get; set; }
    public string DrawingName { get; set; } = "";
    public string SheetNumber { get; set; } = "";
    public string ScaleNote { get; set; } = "";
    public string Designer { get; set; } = "";
    public string Date { get; set; } = "";

    public FrameItem Clone() => (FrameItem)MemberwiseClone();

    public void Translate(float dx, float dy)
        => Bounds = new RectangleF(Bounds.Left + dx, Bounds.Top + dy, Bounds.Width, Bounds.Height);
}
