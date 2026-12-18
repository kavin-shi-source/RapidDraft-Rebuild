using System.Drawing;
using RapidDraft.Core.Geometry;

namespace RapidDraft.Core.Rendering;

/// <summary>规范化后的可渲染折线。供画布与导出共用。</summary>
public sealed class RenderPolyline
{
    public string ObjectId { get; set; } = "";

    /// <summary>Stable identity of one projected path, independent of its source object.</summary>
    public string PathId { get; set; } = "";

    public string View { get; set; } = "";

    public bool Closed { get; set; }

    public DrawingCurve? Curve { get; set; }

    public bool HiddenLine { get; set; }

    public List<PointF> Points { get; set; } = new List<PointF>();

    public IEnumerable<PointF> BoundsPoints() => Curve is { IsValid: true } ? Curve.Extrema() : Points;

    public RenderPolyline Clone() => new()
    {
        ObjectId = ObjectId, PathId = PathId, View = View, Closed = Closed,
        HiddenLine = HiddenLine, Curve = Curve, Points = new List<PointF>(Points)
    };
}
