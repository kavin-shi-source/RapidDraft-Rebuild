using System.Drawing;
using RapidDraft.Core.Geometry;
using RapidDraft.Core.Rendering;

namespace RapidDraft.Core.Annotation;

/// <summary>局部详图：把圆内内容按 factor 放大复制到目标位置。</summary>
public sealed class DetailViewItem
{
    public string Id { get; set; } = "";

    public PointF Center { get; set; }

    public float Radius { get; set; }

    public float Factor { get; set; } = 2f;

    public string Label { get; set; } = "";
    public string Caption => string.IsNullOrWhiteSpace(Label) ? "" :
        Label + " ×" + Factor.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    public float CaptionSize => Math.Clamp(Radius * Factor * 0.12f, 1f, 500f);
    public PointF CaptionPosition => new(Destination.X, Destination.Y - Radius * Factor - CaptionSize * 1.5f);

    public PointF Destination { get; set; }

    /// <summary>放大复制后的内容折线。</summary>
    public List<RenderPolyline> Content { get; set; } = new List<RenderPolyline>();

    /// <summary>目标处的详图圆（采样折线）。</summary>
    public List<PointF> DestinationCircle(int segments = 64)
        => Circle3.SampleArc(Destination, Radius * Factor, 0f, MathF.Tau, segments);

    public DetailViewItem Clone() => new DetailViewItem
    {
        Id = Id,
        Center = Center,
        Radius = Radius,
        Factor = Factor,
        Label = Label,
        Destination = Destination,
        Content = Content.Select(p => new RenderPolyline
        {
            ObjectId = p.ObjectId,
            View = p.View,
            Closed = p.Closed,
            HiddenLine = p.HiddenLine,
            Points = new List<PointF>(p.Points)
        }).ToList()
    };

    public void Translate(float dx, float dy)
    {
        Center = new PointF(Center.X + dx, Center.Y + dy);
        Destination = new PointF(Destination.X + dx, Destination.Y + dy);
        foreach (RenderPolyline p in Content)
        {
            for (int i = 0; i < p.Points.Count; i++)
            {
                p.Points[i] = new PointF(p.Points[i].X + dx, p.Points[i].Y + dy);
            }
        }
    }
}
