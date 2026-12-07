using System.Drawing;

namespace RapidDraft.Core.Rendering;

/// <summary>规范化后的可渲染折线。供画布与导出共用。</summary>
public sealed class RenderPolyline
{
    public string ObjectId { get; set; } = "";

    public string View { get; set; } = "";

    public bool Closed { get; set; }

    public bool HiddenLine { get; set; }

    public List<PointF> Points { get; set; } = new List<PointF>();
}
