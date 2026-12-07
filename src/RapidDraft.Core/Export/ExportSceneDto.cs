using System.Drawing;
using RapidDraft.Core.Annotation;
using RapidDraft.Core.Dimension;
using RapidDraft.Core.Hatch;
using RapidDraft.Core.Rendering;

namespace RapidDraft.Core.Export;

/// <summary>
/// 本地导出渲染器的输入契约。M1 用固定默认（单图层 "0"、线宽 0.2mm、
/// 隐藏线虚线且 ×0.75、淡显 100、比例 1:1）；真实图层管理随 M2 落地。
/// </summary>
public sealed class ExportSceneDto
{
    public const float DefaultWidth = 0.2f;
    public const float HiddenLineWidthFactor = 0.75f;
    public const float FullFade = 100f;
    public const string DefaultLayer = "0";

    public List<ExportPolylineDto> Polylines { get; } = new List<ExportPolylineDto>();

    public List<ColorPlanTriangle> ColorPlans { get; } = new List<ColorPlanTriangle>();

    public List<DimensionGeometry> Dimensions { get; } = new List<DimensionGeometry>();

    public List<TextItem> Texts { get; } = new List<TextItem>();

    public List<LeaderItem> Leaders { get; } = new List<LeaderItem>();

    public List<HatchItem> Hatches { get; } = new List<HatchItem>();

    public List<FrameItem> Frames { get; } = new List<FrameItem>();

    public List<DetailViewItem> DetailViews { get; } = new List<DetailViewItem>();

    public RectangleF Bounds { get; set; }

    /// <summary>Page bounds must include displaced dimension labels and their leaders.</summary>
    public RectangleF BoundsIncludingDimensions()
    {
        RectangleF bounds = Bounds;
        bool hasBounds = Polylines.Count > 0 || ColorPlans.Count > 0 || bounds.Width > 0 || bounds.Height > 0;
        foreach (var dimension in Dimensions)
        {
            foreach (var line in dimension.Lines) { Include(line.A); Include(line.B); }
            foreach (var arc in dimension.Arcs) foreach (var p in arc) Include(p);
            foreach (var arrow in dimension.Arrows) foreach (var p in arrow) Include(p);
            if (dimension.Texts.Count > 0)
            {
                var label = DimensionCollisionLayout.LabelBounds(dimension);
                Include(new PointF(label.Left, label.Top));
                Include(new PointF(label.Right, label.Bottom));
            }
        }
        foreach (var text in Texts) IncludeLabel(text.Position, text.Rotation, text.Value, text.Size);
        foreach (var leader in Leaders)
        {
            var points = leader.EffectivePoints;
            foreach (var p in points) Include(p);
            if (points.Count > 0) IncludeLabel(points[^1], 0, leader.Text, leader.TextSize);
        }
        foreach (var hatch in Hatches) foreach (var p in hatch.Region) Include(p);
        foreach (var frame in Frames)
        {
            Include(new PointF(frame.Bounds.Left, frame.Bounds.Top));
            Include(new PointF(frame.Bounds.Right, frame.Bounds.Bottom));
        }
        foreach (var detail in DetailViews)
        {
            foreach (var p in detail.DestinationCircle()) Include(p);
            foreach (var path in detail.Content) foreach (var p in path.Points) Include(p);
        }
        if (bounds.Width <= 0) bounds.Inflate(0.5f, 0);
        if (bounds.Height <= 0) bounds.Inflate(0, 0.5f);
        return bounds;

        void IncludeLabel(PointF position, float rotation, string text, float size)
        {
            var label = DimensionCollisionLayout.LabelBounds(position, rotation, text, size);
            Include(new PointF(label.Left, label.Top));
            Include(new PointF(label.Right, label.Bottom));
        }

        void Include(PointF point)
        {
            var rect = new RectangleF(point.X, point.Y, 0, 0);
            bounds = hasBounds ? RectangleF.Union(bounds, rect) : rect;
            hasBounds = true;
        }
    }

    public static ExportSceneDto From(
        RenderModel model,
        CanvasScene? scene = null,
        DimensionStyle? dimensionStyle = null,
        IReadOnlyList<ExportLayerInfo>? layers = null)
    {
        model = model.WithEdits(scene);
        var dto = new ExportSceneDto { Bounds = model.Bounds };
        foreach (ColorPlanTriangle t in model.ColorPlans)
        {
            dto.ColorPlans.Add(t);
        }
        foreach (RenderPolyline rp in model.Polylines)
        {
            ExportLayerInfo? layer = ResolveLayer(rp, scene, layers);
            dto.Polylines.Add(new ExportPolylineDto
            {
                Points = rp.Points,
                Closed = rp.Closed,
                Curve = rp.Curve,
                CadLayer = layer?.Name ?? DefaultLayer,
                Width = layer != null ? layer.WidthScale : (rp.HiddenLine ? DefaultWidth * HiddenLineWidthFactor : DefaultWidth),
                Dashed = layer != null ? layer.Dashed : rp.HiddenLine,
                Fade = layer?.Fade ?? FullFade
            });
        }

        if (scene != null)
        {
            var style = dimensionStyle ?? new DimensionStyle();
            foreach (DimensionItem d in scene.Dimensions)
            {
                dto.Dimensions.Add(DimensionGeometry.Compute(d, style));
            }
            foreach (TextItem t in scene.Texts)
            {
                dto.Texts.Add(t);
            }
            foreach (LeaderItem l in scene.Leaders)
            {
                dto.Leaders.Add(l);
            }
            foreach (HatchItem h in scene.Hatches)
            {
                dto.Hatches.Add(h);
            }
            foreach (FrameItem f in scene.Frames)
            {
                dto.Frames.Add(f);
            }
            foreach (DetailViewItem dv in scene.DetailViews)
            {
                dto.DetailViews.Add(dv);
            }
        }
        return dto;
    }

    private static ExportLayerInfo? ResolveLayer(
        RenderPolyline rp,
        CanvasScene? scene,
        IReadOnlyList<ExportLayerInfo>? layers)
    {
        if (scene != null && layers != null &&
            (scene.LayerAssignments.TryGetValue(rp.PathId, out string? layerId) ||
             scene.LayerAssignments.TryGetValue(rp.ObjectId, out layerId)))
        {
            foreach (ExportLayerInfo l in layers)
            {
                if (string.Equals(l.Id, layerId, StringComparison.OrdinalIgnoreCase))
                {
                    return l;
                }
            }
        }
        return null;
    }
}
