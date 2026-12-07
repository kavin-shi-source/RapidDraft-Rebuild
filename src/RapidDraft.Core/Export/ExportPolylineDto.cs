using System.Drawing;
using RapidDraft.Core.Geometry;

namespace RapidDraft.Core.Export;

public sealed class ExportPolylineDto
{
    public List<PointF> Points { get; set; } = new List<PointF>();

    public bool Closed { get; set; }

    public DrawingCurve? Curve { get; set; }

    public string CadLayer { get; set; } = "0";

    public float Width { get; set; }

    public bool Dashed { get; set; }

    public float Fade { get; set; } = 100f;
    public string ColorHex { get; set; } = "";
    public bool Locked { get; set; }
}
